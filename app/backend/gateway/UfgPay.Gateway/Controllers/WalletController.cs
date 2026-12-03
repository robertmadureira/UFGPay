using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UfgPay.Gateway.Application.DTOs;
using UfgPay.Gateway.Application.Interfaces;
using UfgPay.WalletService.Grpc;

namespace UfgPay.Gateway.Controllers;

[ApiController]
[Route("api/v1/wallet")]
[Authorize]
public class WalletController : ControllerBase
{
    private readonly WalletGrpcService.WalletGrpcServiceClient _walletClient;
    private readonly ICacheService _cacheService;
    private readonly IValidator<TopupPixRequest> _topupValidator;
    private readonly ILogger<WalletController> _logger;

    public WalletController(
        WalletGrpcService.WalletGrpcServiceClient walletClient,
        ICacheService cacheService,
        IValidator<TopupPixRequest> topupValidator,
        ILogger<WalletController> logger)
    {
        _walletClient = walletClient;
        _cacheService = cacheService;
        _topupValidator = topupValidator;
        _logger = logger;
    }

    [HttpGet("balance")]
    [ProducesResponseType(typeof(BalanceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetBalance([FromQuery] bool refresh = false)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        _logger.LogInformation("[WalletController.GetBalance] Consultando saldo para UserId: {UserId} (Refresh={Refresh})", userId, refresh);

        string cacheKey = $"ufgpay:wallet:balance:{userId}";

        if (!refresh)
        {
            var cachedBalance = await _cacheService.GetAsync<BalanceDto>(cacheKey);
            if (cachedBalance != null)
            {
                _logger.LogDebug("[WalletController.GetBalance] Retornando saldo do cache Redis para UserId: {UserId}", userId);
                Response.Headers["X-Cache"] = "HIT";
                return Ok(cachedBalance);
            }
        }

        var balanceResponse = await _walletClient.GetBalanceAsync(
            new GetBalanceRequest { UserId = userId.ToString() },
            deadline: DateTime.UtcNow.AddSeconds(8));

        var balanceDto = new BalanceDto(
            userId,
            balanceResponse.SaldoCentavos,
            balanceResponse.SaldoCentavos / 100.0m,
            balanceResponse.Bloqueada
        );

        await _cacheService.SetAsync(cacheKey, balanceDto, TimeSpan.FromSeconds(60));
        Response.Headers["X-Cache"] = "MISS";

        return Ok(balanceDto);
    }

    /// <summary>
    /// Retorna o extrato completo da carteira (entradas PIX, consumos no campus e estornos compensatórios).
    /// </summary>
    [HttpGet("statement")]
    [ProducesResponseType(typeof(StatementResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetStatement([FromQuery] int limite = 50, [FromQuery] bool refresh = false)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        _logger.LogInformation("[WalletController.GetStatement] Consultando extrato para UserId: {UserId} (Limite={Limite}, Refresh={Refresh})",
            userId, limite, refresh);

        string cacheKey = $"ufgpay:wallet:statement:{userId}";

        if (!refresh && limite == 50)
        {
            var cachedStatement = await _cacheService.GetAsync<StatementResponseDto>(cacheKey);
            if (cachedStatement != null)
            {
                Response.Headers["X-Cache"] = "HIT";
                return Ok(cachedStatement);
            }
        }

        var grpcResponse = await _walletClient.GetStatementAsync(
            new GetStatementRequest { UserId = userId.ToString(), Limite = limite },
            deadline: DateTime.UtcNow.AddSeconds(8));

        var items = grpcResponse.Transacoes.Select(t => new StatementItemResponseDto(
            t.Id,
            t.Tipo,
            t.ValorCentavos,
            t.ValorCentavos / 100.0m,
            t.Descricao,
            t.CriadoEm
        )).ToList();

        decimal totalDepositos = items
            .Where(i => i.Tipo.Equals("DEPOSITO_PIX", StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.ValorReais);

        decimal totalGastos = items
            .Where(i => i.Tipo.Equals("DEBITO_CONSUMO", StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.ValorReais);

        decimal totalEstornos = items
            .Where(i => i.Tipo.Equals("ESTORNO", StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.ValorReais);

        var result = new StatementResponseDto(
            userId,
            grpcResponse.SaldoAtualCentavos,
            grpcResponse.SaldoAtualCentavos / 100.0m,
            totalDepositos,
            totalGastos,
            totalEstornos,
            items
        );

        if (limite == 50)
        {
            await _cacheService.SetAsync(cacheKey, result, TimeSpan.FromSeconds(30));
        }

        Response.Headers["X-Cache"] = "MISS";
        return Ok(result);
    }

    [HttpPost("topup-pix")]
    [ProducesResponseType(typeof(TopupPixResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> TopupPix([FromBody] TopupPixRequest request)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        _logger.LogInformation("[WalletController.TopupPix] Solicitação de recarga PIX. UserId: {UserId}, ValorCentavos: {ValorCentavos}",
            userId, request.ValorCentavos);

        var validationResult = await _topupValidator.ValidateAsync(request);
        if (!validationResult.IsValid)
        {
            _logger.LogWarning("[WalletController.TopupPix] Falha na validação do valor de recarga");
            return BadRequest(new { sucesso = false, erros = validationResult.Errors.Select(e => e.ErrorMessage) });
        }

        string chavePix = string.IsNullOrWhiteSpace(request.ChavePix) ? Guid.NewGuid().ToString("N") : request.ChavePix;

        var depositResponse = await _walletClient.DepositPixAsync(
            new DepositPixRequest
            {
                UserId = userId.ToString(),
                ValorCentavos = request.ValorCentavos,
                ChaveTransacao = chavePix
            },
            deadline: DateTime.UtcNow.AddSeconds(10));

        if (!depositResponse.Sucesso)
        {
            _logger.LogWarning("[WalletController.TopupPix] Falha no depósito via gRPC: {Mensagem}", depositResponse.Mensagem);
            return BadRequest(new { sucesso = false, mensagem = depositResponse.Mensagem });
        }

        // Invalidação Proativa de Cache (Saldo e Extrato)
        await _cacheService.RemoveAsync($"ufgpay:wallet:balance:{userId}");
        await _cacheService.RemoveAsync($"ufgpay:wallet:statement:{userId}");

        _logger.LogInformation("[WalletController.TopupPix] Recarga concluída. Novo Saldo: {NovoSaldo}", depositResponse.NovoSaldoCentavos);

        return Ok(new TopupPixResponse(
            Sucesso: true,
            Mensagem: "Recarga PIX creditada com sucesso.",
            NovoSaldoCentavos: depositResponse.NovoSaldoCentavos,
            NovoSaldoReais: depositResponse.NovoSaldoCentavos / 100.0m,
            TransacaoId: depositResponse.TransacaoId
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
