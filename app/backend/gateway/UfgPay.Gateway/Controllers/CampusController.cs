using FluentValidation;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UfgPay.CampusService.Grpc;
using UfgPay.Gateway.Application.DTOs;
using UfgPay.Gateway.Application.Interfaces;

namespace UfgPay.Gateway.Controllers;

[ApiController]
[Route("api/v1/campus")]
[Authorize]
public class CampusController : ControllerBase
{
    private readonly CampusGrpcService.CampusGrpcServiceClient _campusClient;
    private readonly ICacheService _cacheService;
    private readonly IValidator<CheckoutRequest> _checkoutValidator;
    private readonly ILogger<CampusController> _logger;

    public CampusController(
        CampusGrpcService.CampusGrpcServiceClient campusClient,
        ICacheService cacheService,
        IValidator<CheckoutRequest> checkoutValidator,
        ILogger<CampusController> logger)
    {
        _campusClient = campusClient;
        _cacheService = cacheService;
        _checkoutValidator = checkoutValidator;
        _logger = logger;
    }

    /// <summary>
    /// Retorna o catálogo de serviços ativos do campus (com Cache-Aside de 30 minutos e Degradação Graciosa em queda).
    /// </summary>
    [HttpGet("services")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(List<CampusServiceItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetServices([FromQuery] bool refresh = false)
    {
        _logger.LogInformation("[CampusController.GetServices] Consultando catálogo de serviços (Refresh={Refresh})", refresh);

        const string cacheKey = "ufgpay:campus:services";

        var cached = await _cacheService.GetAsync<List<CampusServiceItemDto>>(cacheKey);
        if (!refresh && cached != null)
        {
            _logger.LogDebug("[CampusController.GetServices] Retornando catálogo a partir do cache Redis");
            Response.Headers["X-Cache"] = "HIT";
            return Ok(cached);
        }

        try
        {
            var response = await _campusClient.ListServicesAsync(
                new EmptyRequest(),
                deadline: DateTime.UtcNow.AddSeconds(8));

            var result = response.Servicos.Select(s => new CampusServiceItemDto(
                s.Id,
                s.EstabelecimentoId,
                s.Nome,
                s.PrecoCentavos,
                s.PrecoCentavos / 100.0m
            )).ToList();

            await _cacheService.SetAsync(cacheKey, result, TimeSpan.FromMinutes(30));
            Response.Headers["X-Cache"] = "MISS";

            return Ok(result);
        }
        catch (RpcException ex) when ((ex.StatusCode is Grpc.Core.StatusCode.Unavailable or Grpc.Core.StatusCode.DeadlineExceeded) && cached != null)
        {
            _logger.LogWarning(ex,
                "[Degradação Graciosa] CampusService indisponível após tentativas de Retry, mas catálogo foi servido com sucesso pelo Cache Redis!");
            Response.Headers["X-Cache"] = "STALE-FALLBACK";
            return Ok(cached);
        }
    }

    /// <summary>
    /// Delega o Checkout ao CampusService (que busca o preço oficial no banco e executa Débito/Estorno via gRPC direto no WalletService).
    /// </summary>
    [HttpPost("checkout")]
    [ProducesResponseType(typeof(CheckoutResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        _logger.LogInformation("[CampusController.Checkout] Iniciando checkout seguro. UserId: {UserId}, ServicoId: {ServicoId}",
            userId, request.ServicoId);

        var validationResult = await _checkoutValidator.ValidateAsync(request);
        if (!validationResult.IsValid)
        {
            return BadRequest(new { sucesso = false, erros = validationResult.Errors.Select(e => e.ErrorMessage) });
        }

        var orderResponse = await _campusClient.ProcessOrderAsync(
            new ProcessOrderRequest
            {
                UserId = userId.ToString(),
                ServicoId = request.ServicoId
            },
            deadline: DateTime.UtcNow.AddSeconds(15));

        // Purga caches financeiros sempre que houve movimentação (compra concluída ou débito + estorno)
        if (orderResponse.Sucesso || orderResponse.EstornoExecutado)
        {
            await _cacheService.RemoveAsync($"ufgpay:wallet:balance:{userId}");
            await _cacheService.RemoveAsync($"ufgpay:wallet:statement:{userId}");
        }

        if (!orderResponse.Sucesso)
        {
            var failureDto = new CheckoutResponse(
                Sucesso: false,
                ValorCobradoCentavos: orderResponse.ValorCobradoCentavos,
                ValorCobradoReais: orderResponse.ValorCobradoCentavos / 100.0m,
                NovoSaldoCentavos: orderResponse.NovoSaldoCentavos,
                NovoSaldoReais: orderResponse.NovoSaldoCentavos / 100.0m,
                EstornoExecutado: orderResponse.EstornoExecutado,
                Mensagem: orderResponse.Mensagem
            );

            // Se houve falha interna de emissão com estorno compensatório da Saga, retorna 503 demonstrando tolerância a falhas
            if (orderResponse.EstornoExecutado)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, failureDto);
            }

            return BadRequest(failureDto);
        }

        _logger.LogInformation("[CampusController.Checkout] Checkout concluído! Voucher: {Voucher}, ValorOficial: {Valor}",
            orderResponse.CodigoVoucher, orderResponse.ValorCobradoCentavos);

        return StatusCode(StatusCodes.Status201Created, new CheckoutResponse(
            Sucesso: true,
            PedidoId: orderResponse.PedidoId,
            CodigoVoucher: orderResponse.CodigoVoucher,
            ValorCobradoCentavos: orderResponse.ValorCobradoCentavos,
            ValorCobradoReais: orderResponse.ValorCobradoCentavos / 100.0m,
            NovoSaldoCentavos: orderResponse.NovoSaldoCentavos,
            NovoSaldoReais: orderResponse.NovoSaldoCentavos / 100.0m,
            EstornoExecutado: false,
            Mensagem: orderResponse.Mensagem
        ));
    }

    private bool TryGetAuthenticatedUserId(out Guid userId)
    {
        userId = Guid.Empty;
        if (HttpContext.Items.TryGetValue("UserId", out var item) && item is Guid id)
        {
            userId = id;
            return true;
        }

        var sub = User.FindFirst("sub")?.Value
               ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        return Guid.TryParse(sub, out userId);
    }
}
