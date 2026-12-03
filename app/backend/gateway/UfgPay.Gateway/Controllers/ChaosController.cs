using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UfgPay.CampusService.Grpc;
using UfgPay.Gateway.Application.DTOs;
using UfgPay.WalletService.Grpc;

namespace UfgPay.Gateway.Controllers;

/// <summary>
/// Controlador para simulação ajustável de falhas (Chaos Engineering) durante demonstrações acadêmicas.
/// </summary>
[ApiController]
[Route("api/v1/chaos")]
[AllowAnonymous]
public class ChaosController : ControllerBase
{
    private readonly CampusGrpcService.CampusGrpcServiceClient _campusClient;
    private readonly WalletGrpcService.WalletGrpcServiceClient _walletClient;
    private readonly ILogger<ChaosController> _logger;

    public ChaosController(
        CampusGrpcService.CampusGrpcServiceClient campusClient,
        WalletGrpcService.WalletGrpcServiceClient walletClient,
        ILogger<ChaosController> logger)
    {
        _campusClient = campusClient;
        _walletClient = walletClient;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ChaosStateDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus()
    {
        var campusState = await _campusClient.GetChaosStateAsync(new EmptyRequest(), deadline: DateTime.UtcNow.AddSeconds(5));
        var walletState = await _walletClient.GetChaosStateAsync(new GetWalletChaosRequest(), deadline: DateTime.UtcNow.AddSeconds(5));

        return Ok(new ChaosStateDto(
            CampusOutage: campusState.SimulateOutage,
            CampusVoucherFailure: campusState.SimulateVoucherFailure,
            WalletOutage: walletState.SimulateOutage,
            Mensagem: DescribeState(campusState.SimulateOutage, campusState.SimulateVoucherFailure, walletState.SimulateOutage)
        ));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ChaosStateDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus([FromBody] ChaosUpdateRequest request)
    {
        _logger.LogWarning(
            "[CHAOS CONTROLLER] Atualizando simulação -> CampusOutage={CampusOutage}, VoucherFailure={VoucherFailure}, WalletOutage={WalletOutage}",
            request.CampusOutage, request.CampusVoucherFailure, request.WalletOutage);

        var campusState = await _campusClient.SetChaosStateAsync(
            new SetCampusChaosRequest
            {
                SimulateOutage = request.CampusOutage,
                SimulateVoucherFailure = request.CampusVoucherFailure
            },
            deadline: DateTime.UtcNow.AddSeconds(5));

        var walletState = await _walletClient.SetChaosStateAsync(
            new SetWalletChaosRequest
            {
                SimulateOutage = request.WalletOutage
            },
            deadline: DateTime.UtcNow.AddSeconds(5));

        return Ok(new ChaosStateDto(
            CampusOutage: campusState.SimulateOutage,
            CampusVoucherFailure: campusState.SimulateVoucherFailure,
            WalletOutage: walletState.SimulateOutage,
            Mensagem: DescribeState(campusState.SimulateOutage, campusState.SimulateVoucherFailure, walletState.SimulateOutage)
        ));
    }

    [HttpPost("reset")]
    [ProducesResponseType(typeof(ChaosStateDto), StatusCodes.Status200OK)]
    public Task<IActionResult> Reset()
    {
        return UpdateStatus(new ChaosUpdateRequest(false, false, false));
    }

    private static string DescribeState(bool campusOutage, bool voucherFailure, bool walletOutage)
    {
        if (!campusOutage && !voucherFailure && !walletOutage)
            return "Todos os microsserviços operando normalmente (100% saudáveis).";

        var ativos = new List<string>();
        if (campusOutage) ativos.Add("Queda do CampusService (StatusCode.Unavailable)");
        if (voucherFailure) ativos.Add("Falha pós-débito no Voucher (Teste de Saga / Estorno)");
        if (walletOutage) ativos.Add("Queda do WalletService (StatusCode.Unavailable)");

        return $"Simulação ativa: {string.Join(" + ", ativos)}";
    }
}
