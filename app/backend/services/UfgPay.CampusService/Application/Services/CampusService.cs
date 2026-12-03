using Grpc.Core;
using Microsoft.Extensions.Logging;
using UfgPay.CampusService.Application.DTOs;
using UfgPay.CampusService.Application.Interfaces;
using UfgPay.CampusService.Domain.Entities;
using UfgPay.CampusService.Domain.Interfaces;
using UfgPay.CampusService.Grpc;
using UfgPay.WalletService.Grpc;

namespace UfgPay.CampusService.Application.Services;

/// <summary>
/// Implementação dos casos de uso de Catálogo do Campus e Saga de Checkout com chamada gRPC ao WalletService.
/// </summary>
public class CampusService : ICampusService
{
    private readonly ICampusRepository _campusRepository;
    private readonly WalletGrpcService.WalletGrpcServiceClient _walletClient;
    private readonly CampusChaosState _chaosState;
    private readonly ILogger<CampusService> _logger;

    public CampusService(
        ICampusRepository campusRepository,
        WalletGrpcService.WalletGrpcServiceClient walletClient,
        CampusChaosState chaosState,
        ILogger<CampusService> logger)
    {
        _campusRepository = campusRepository;
        _walletClient = walletClient;
        _chaosState = chaosState;
        _logger = logger;
    }

    public async Task<List<CampusServiceModelDto>> ListActiveServicesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[CampusService.ListActiveServicesAsync] Consultando catálogo de serviços ativos no campus");

        var services = await _campusRepository.GetActiveServicesAsync(cancellationToken);
        _logger.LogInformation("[CampusService.ListActiveServicesAsync] Encontrados {Count} serviços ativos", services.Count);

        return services.Select(s => new CampusServiceModelDto(
            s.Id,
            s.EstabelecimentoId,
            s.Nome,
            s.PrecoCentavos
        )).ToList();
    }

    /// <summary>
    /// Orquestra o pedido usando o preço oficial do banco do Campus e comunicando-se via gRPC direto com o WalletService
    /// para débito e, em caso de falha na emissão do voucher, estorno compensatório automático (Saga).
    /// </summary>
    public async Task<OrderResultDto> ProcessOrderAsync(Guid userId, Guid servicoId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[CampusService.ProcessOrderAsync] Processando pedido. UserId: {UserId}, ServicoId: {ServicoId}",
            userId, servicoId);

        // 1. Obtém o preço oficial exclusivamente da base ufg_campus_db (nunca confia no cliente)
        var serviceItem = await _campusRepository.GetServiceByIdAsync(servicoId, cancellationToken);
        if (serviceItem == null || !serviceItem.Ativo)
        {
            _logger.LogWarning("[CampusService.ProcessOrderAsync] Serviço não encontrado ou inativo: {ServicoId}", servicoId);
            return new OrderResultDto(false, Mensagem: "Serviço solicitado não está ativo ou disponível.");
        }

        long precoOficialCentavos = serviceItem.PrecoCentavos;

        // 2. Chamada gRPC Inter-Serviços: CampusService -> WalletService (Débito com Retry Automático)
        _logger.LogInformation("[CampusService.ProcessOrderAsync] Solicitando débito oficial de {Valor} centavos ({Nome}) via gRPC ao WalletService",
            precoOficialCentavos, serviceItem.Nome);

        var debitResponse = await _walletClient.DebitBalanceAsync(
            new DebitBalanceRequest
            {
                UserId = userId.ToString(),
                ValorCentavos = precoOficialCentavos,
                Descricao = $"Consumo Campus: {serviceItem.Nome}"
            },
            deadline: DateTime.UtcNow.AddSeconds(8),
            cancellationToken: cancellationToken);

        if (!debitResponse.Sucesso)
        {
            _logger.LogWarning("[CampusService.ProcessOrderAsync] Débito recusado pelo WalletService para UserId: {UserId}. Motivo: {Motivo}",
                userId, debitResponse.Mensagem);

            return new OrderResultDto(
                Sucesso: false,
                Mensagem: string.IsNullOrWhiteSpace(debitResponse.Mensagem)
                    ? "Saldo insuficiente para realizar a compra."
                    : debitResponse.Mensagem,
                ValorCobradoCentavos: precoOficialCentavos,
                NovoSaldoCentavos: debitResponse.NovoSaldoCentavos);
        }

        // 3. Etapa crítica: geração e persistência do voucher (protegida por Saga de Estorno)
        try
        {
            if (_chaosState.SimulateVoucherFailure)
            {
                _logger.LogError("[CHAOS MODE - CampusService] Simulando falha pós-débito na emissão do voucher para disparar Saga de Estorno!");
                throw new InvalidOperationException("Falha simulada (Chaos Mode) ao gerar o voucher digital no CampusService.");
            }

            var order = ConsumptionOrder.Create(userId, servicoId, precoOficialCentavos);

            await _campusRepository.AddOrderAsync(order, cancellationToken);
            await _campusRepository.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("[CampusService.ProcessOrderAsync] Pedido emitido com sucesso! PedidoId: {PedidoId}, Voucher: {Voucher}",
                order.Id, order.CodigoVoucher);

            return new OrderResultDto(
                Sucesso: true,
                PedidoId: order.Id,
                CodigoVoucher: order.CodigoVoucher,
                Mensagem: "Compra realizada com sucesso! Apresente o código do voucher no balcão.",
                ValorCobradoCentavos: precoOficialCentavos,
                NovoSaldoCentavos: debitResponse.NovoSaldoCentavos,
                EstornoExecutado: false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CampusService.ProcessOrderAsync] Falha após débito! Executando Saga de Compensação via gRPC (WalletService.RefundBalance)...");

            try
            {
                var refundResponse = await _walletClient.RefundBalanceAsync(
                    new RefundBalanceRequest
                    {
                        UserId = userId.ToString(),
                        ValorCentavos = precoOficialCentavos,
                        Motivo = $"Falha na emissão do voucher ({serviceItem.Nome})"
                    },
                    deadline: DateTime.UtcNow.AddSeconds(8),
                    cancellationToken: CancellationToken.None);

                return new OrderResultDto(
                    Sucesso: false,
                    Mensagem: $"Falha ao emitir o voucher no CampusService. Estorno compensatório automático de R$ {precoOficialCentavos / 100.0m:F2} realizado na sua carteira!",
                    ValorCobradoCentavos: precoOficialCentavos,
                    NovoSaldoCentavos: refundResponse.NovoSaldoCentavos,
                    EstornoExecutado: refundResponse.Sucesso);
            }
            catch (RpcException refundRpcEx)
            {
                _logger.LogCritical(refundRpcEx, "[CampusService.ProcessOrderAsync] Falha crítica ao executar estorno no WalletService!");
                throw new RpcException(new Status(StatusCode.Unavailable,
                    "Falha na emissão do voucher e o WalletService está indisponível para concluir o estorno imediato."));
            }
        }
    }
}
