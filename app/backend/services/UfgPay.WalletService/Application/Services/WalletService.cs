using Microsoft.Extensions.Logging;
using UfgPay.WalletService.Application.DTOs;
using UfgPay.WalletService.Application.Interfaces;
using UfgPay.WalletService.Domain.Entities;
using UfgPay.WalletService.Domain.Interfaces;

namespace UfgPay.WalletService.Application.Services;

/// <summary>
/// Implementação dos casos de uso de Carteira, Estorno e Extrato financeiro.
/// </summary>
public class WalletService : IWalletService
{
    private readonly IWalletRepository _walletRepository;
    private readonly ILogger<WalletService> _logger;

    public WalletService(IWalletRepository walletRepository, ILogger<WalletService> logger)
    {
        _walletRepository = walletRepository;
        _logger = logger;
    }

    public async Task<OperationResultDto> CreateAccountAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[WalletService.CreateAccountAsync] Inicializando conta para UserId: {UserId}", userId);

        var existing = await _walletRepository.GetAccountByUserIdAsync(userId, cancellationToken);
        if (existing != null)
        {
            _logger.LogWarning("[WalletService.CreateAccountAsync] Conta já existente para UserId: {UserId}", userId);
            return new OperationResultDto(true, "Conta já existe.", existing.SaldoCentavos);
        }

        var account = Account.Create(userId);
        await _walletRepository.AddAccountAsync(account, cancellationToken);
        await _walletRepository.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("[WalletService.CreateAccountAsync] Conta criada com sucesso para UserId: {UserId}", userId);
        return new OperationResultDto(true, "Conta criada com sucesso.", 0);
    }

    public async Task<BalanceResultDto?> GetBalanceAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[WalletService.GetBalanceAsync] Consultando saldo para UserId: {UserId}", userId);

        var account = await _walletRepository.GetAccountByUserIdAsync(userId, cancellationToken);
        if (account == null)
        {
            _logger.LogWarning("[WalletService.GetBalanceAsync] Conta não encontrada para UserId: {UserId}", userId);
            return null;
        }

        return new BalanceResultDto(account.UserId, account.SaldoCentavos, account.Bloqueada);
    }

    public async Task<OperationResultDto> DepositPixAsync(Guid userId, long valorCentavos, string chaveTransacao, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[WalletService.DepositPixAsync] Iniciando depósito PIX. UserId: {UserId}, ValorCentavos: {ValorCentavos}, Chave: {Chave}",
            userId, valorCentavos, chaveTransacao);

        if (valorCentavos <= 0)
        {
            _logger.LogWarning("[WalletService.DepositPixAsync] Valor inválido para depósito: {ValorCentavos}", valorCentavos);
            return new OperationResultDto(false, "O valor de depósito deve ser maior que zero.", 0);
        }

        var account = await _walletRepository.GetAccountByUserIdForUpdateAsync(userId, cancellationToken);
        if (account == null)
        {
            _logger.LogWarning("[WalletService.DepositPixAsync] Conta não encontrada. Criando nova conta para UserId: {UserId}", userId);
            account = Account.Create(userId);
            await _walletRepository.AddAccountAsync(account, cancellationToken);
        }

        try
        {
            account.Creditar(valorCentavos);

            var transaction = TransactionRecord.Create(
                userId,
                "DEPOSITO_PIX",
                valorCentavos,
                $"Depósito via Pix (Ref: {chaveTransacao})");

            await _walletRepository.AddTransactionAsync(transaction, cancellationToken);
            await _walletRepository.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("[WalletService.DepositPixAsync] Depósito concluído. UserId: {UserId}, NovoSaldo: {NovoSaldo}, TransacaoId: {TransacaoId}",
                userId, account.SaldoCentavos, transaction.Id);

            return new OperationResultDto(true, "Depósito realizado com sucesso.", account.SaldoCentavos, transaction.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[WalletService.DepositPixAsync] Erro ao processar depósito para UserId: {UserId}", userId);
            return new OperationResultDto(false, ex.Message, account.SaldoCentavos);
        }
    }

    public async Task<OperationResultDto> DebitBalanceAsync(Guid userId, long valorCentavos, string descricao, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[WalletService.DebitBalanceAsync] Iniciando débito. UserId: {UserId}, ValorCentavos: {ValorCentavos}, Descricao: {Descricao}",
            userId, valorCentavos, descricao);

        if (valorCentavos <= 0)
        {
            _logger.LogWarning("[WalletService.DebitBalanceAsync] Valor inválido para débito: {ValorCentavos}", valorCentavos);
            return new OperationResultDto(false, "O valor de débito deve ser maior que zero.", 0);
        }

        var account = await _walletRepository.GetAccountByUserIdForUpdateAsync(userId, cancellationToken);
        if (account == null)
        {
            _logger.LogWarning("[WalletService.DebitBalanceAsync] Conta não encontrada para UserId: {UserId}", userId);
            return new OperationResultDto(false, "Conta não encontrada.", 0);
        }

        try
        {
            account.Debitar(valorCentavos);

            var transaction = TransactionRecord.Create(
                userId,
                "DEBITO_CONSUMO",
                valorCentavos,
                descricao);

            await _walletRepository.AddTransactionAsync(transaction, cancellationToken);
            await _walletRepository.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("[WalletService.DebitBalanceAsync] Débito concluído com sucesso. UserId: {UserId}, NovoSaldo: {NovoSaldo}, TransacaoId: {TransacaoId}",
                userId, account.SaldoCentavos, transaction.Id);

            return new OperationResultDto(true, "Débito realizado com sucesso.", account.SaldoCentavos, transaction.Id);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "[WalletService.DebitBalanceAsync] Regra de negócio violada no débito: {Message}", ex.Message);
            return new OperationResultDto(false, ex.Message, account.SaldoCentavos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[WalletService.DebitBalanceAsync] Falha inesperada durante débito para UserId: {UserId}", userId);
            return new OperationResultDto(false, "Falha interna ao processar débito.", account.SaldoCentavos);
        }
    }

    /// <summary>
    /// Realiza o estorno compensatório (Saga) creditando de volta o saldo e registrando transação do tipo ESTORNO.
    /// </summary>
    public async Task<OperationResultDto> RefundBalanceAsync(Guid userId, long valorCentavos, string motivo, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("[WalletService.RefundBalanceAsync] Iniciando ESTORNO compensatório via Saga. UserId: {UserId}, ValorCentavos: {ValorCentavos}, Motivo: {Motivo}",
            userId, valorCentavos, motivo);

        if (valorCentavos <= 0)
        {
            return new OperationResultDto(false, "O valor do estorno deve ser maior que zero.", 0);
        }

        var account = await _walletRepository.GetAccountByUserIdForUpdateAsync(userId, cancellationToken);
        if (account == null)
        {
            return new OperationResultDto(false, "Conta não encontrada para estorno.", 0);
        }

        try
        {
            account.Creditar(valorCentavos);

            var descricaoEstorno = string.IsNullOrWhiteSpace(motivo)
                ? "Estorno automático de compensação (Saga)"
                : $"Estorno automático: {motivo}";

            var transaction = TransactionRecord.Create(
                userId,
                "ESTORNO",
                valorCentavos,
                descricaoEstorno);

            await _walletRepository.AddTransactionAsync(transaction, cancellationToken);
            await _walletRepository.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("[WalletService.RefundBalanceAsync] Estorno concluído com sucesso! UserId: {UserId}, NovoSaldo: {NovoSaldo}, TransacaoId: {TransacaoId}",
                userId, account.SaldoCentavos, transaction.Id);

            return new OperationResultDto(true, "Estorno compensatório realizado com sucesso.", account.SaldoCentavos, transaction.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[WalletService.RefundBalanceAsync] Erro ao processar estorno para UserId: {UserId}", userId);
            return new OperationResultDto(false, ex.Message, account.SaldoCentavos);
        }
    }

    /// <summary>
    /// Retorna o extrato financeiro completo (entradas PIX, saídas de consumo e estornos).
    /// </summary>
    public async Task<StatementResultDto> GetStatementAsync(Guid userId, int limit = 50, CancellationToken cancellationToken = default)
    {
        var safeLimit = limit is > 0 and <= 200 ? limit : 50;
        _logger.LogInformation("[WalletService.GetStatementAsync] Consultando extrato para UserId: {UserId}, Limite: {Limite}", userId, safeLimit);

        var account = await _walletRepository.GetAccountByUserIdAsync(userId, cancellationToken);
        var transactions = await _walletRepository.GetTransactionsByUserIdAsync(userId, safeLimit, cancellationToken);

        var items = transactions.Select(t => new StatementItemDto(
            t.Id,
            t.Tipo,
            t.ValorCentavos,
            t.Descricao,
            t.CriadoEm
        )).ToList();

        return new StatementResultDto(userId, account?.SaldoCentavos ?? 0, items);
    }
}
