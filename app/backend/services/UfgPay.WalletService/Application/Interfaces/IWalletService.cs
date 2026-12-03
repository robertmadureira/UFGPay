using UfgPay.WalletService.Application.DTOs;

namespace UfgPay.WalletService.Application.Interfaces;

/// <summary>
/// Contrato do serviço de aplicação para operações de saldo, débito, estorno, extrato e depósitos.
/// </summary>
public interface IWalletService
{
    Task<OperationResultDto> CreateAccountAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<BalanceResultDto?> GetBalanceAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<OperationResultDto> DepositPixAsync(Guid userId, long valorCentavos, string chaveTransacao, CancellationToken cancellationToken = default);
    Task<OperationResultDto> DebitBalanceAsync(Guid userId, long valorCentavos, string descricao, CancellationToken cancellationToken = default);
    Task<OperationResultDto> RefundBalanceAsync(Guid userId, long valorCentavos, string motivo, CancellationToken cancellationToken = default);
    Task<StatementResultDto> GetStatementAsync(Guid userId, int limit = 50, CancellationToken cancellationToken = default);
}
