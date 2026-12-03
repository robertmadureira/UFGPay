using Grpc.Core;
using Microsoft.Extensions.Logging;
using UfgPay.CampusService.Application.Interfaces;

namespace UfgPay.CampusService.Grpc;

/// <summary>
/// Estado em memória para simulação controlada de falhas (Chaos Mode) na apresentação.
/// </summary>
public class CampusChaosState
{
    private volatile bool _simulateOutage;
    private volatile bool _simulateVoucherFailure;

    public bool SimulateOutage
    {
        get => _simulateOutage;
        set => _simulateOutage = value;
    }

    public bool SimulateVoucherFailure
    {
        get => _simulateVoucherFailure;
        set => _simulateVoucherFailure = value;
    }
}

/// <summary>
/// Adaptador gRPC para o catálogo do campus, emissão de vouchers e controle de Chaos Mode.
/// </summary>
public class CampusGrpcServiceImpl : CampusGrpcService.CampusGrpcServiceBase
{
    private readonly ICampusService _campusService;
    private readonly CampusChaosState _chaosState;
    private readonly ILogger<CampusGrpcServiceImpl> _logger;

    public CampusGrpcServiceImpl(
        ICampusService campusService,
        CampusChaosState chaosState,
        ILogger<CampusGrpcServiceImpl> logger)
    {
        _campusService = campusService;
        _chaosState = chaosState;
        _logger = logger;
    }

    private void EnsureServiceAvailable(string operationName)
    {
        if (_chaosState.SimulateOutage)
        {
            _logger.LogError("[CHAOS MODE - CampusService] Simulando queda total na operação {Operation}! Retornando StatusCode.Unavailable.", operationName);
            throw new RpcException(new Status(StatusCode.Unavailable, "CampusService indisponível (Simulação de Queda / Chaos Mode ativa)."));
        }
    }

    public override Task<CampusChaosResponse> SetChaosState(SetCampusChaosRequest request, ServerCallContext context)
    {
        _chaosState.SimulateOutage = request.SimulateOutage;
        _chaosState.SimulateVoucherFailure = request.SimulateVoucherFailure;

        _logger.LogWarning(
            "[CHAOS MODE - CampusService] Estado atualizado -> SimulateOutage: {Outage}, SimulateVoucherFailure: {VoucherFail}",
            _chaosState.SimulateOutage,
            _chaosState.SimulateVoucherFailure);

        return Task.FromResult(new CampusChaosResponse
        {
            SimulateOutage = _chaosState.SimulateOutage,
            SimulateVoucherFailure = _chaosState.SimulateVoucherFailure
        });
    }

    public override Task<CampusChaosResponse> GetChaosState(EmptyRequest request, ServerCallContext context)
    {
        return Task.FromResult(new CampusChaosResponse
        {
            SimulateOutage = _chaosState.SimulateOutage,
            SimulateVoucherFailure = _chaosState.SimulateVoucherFailure
        });
    }

    public override async Task<ServiceListResponse> ListServices(EmptyRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(ListServices));
        _logger.LogInformation("[CampusGrpcServiceImpl.ListServices] Listando serviços solicitados via gRPC");

        var services = await _campusService.ListActiveServicesAsync(context.CancellationToken);

        var response = new ServiceListResponse();
        foreach (var s in services)
        {
            response.Servicos.Add(new ServiceModel
            {
                Id = s.Id.ToString(),
                EstabelecimentoId = s.EstabelecimentoId,
                Nome = s.Nome,
                PrecoCentavos = s.PrecoCentavos
            });
        }

        return response;
    }

    public override async Task<OrderResponse> ProcessOrder(ProcessOrderRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(ProcessOrder));
        _logger.LogInformation("[CampusGrpcServiceImpl.ProcessOrder] Solicitação de pedido. UserId: {UserId}, ServicoId: {ServicoId}",
            request.UserId, request.ServicoId);

        if (!Guid.TryParse(request.UserId, out var userId) || !Guid.TryParse(request.ServicoId, out var servicoId))
        {
            return new OrderResponse { Sucesso = false, Mensagem = "Identificadores inválidos." };
        }

        var result = await _campusService.ProcessOrderAsync(userId, servicoId, context.CancellationToken);

        return new OrderResponse
        {
            Sucesso = result.Sucesso,
            PedidoId = result.PedidoId?.ToString() ?? string.Empty,
            CodigoVoucher = result.CodigoVoucher ?? string.Empty,
            Mensagem = result.Mensagem ?? string.Empty,
            ValorCobradoCentavos = result.ValorCobradoCentavos,
            NovoSaldoCentavos = result.NovoSaldoCentavos,
            EstornoExecutado = result.EstornoExecutado
        };
    }
}
