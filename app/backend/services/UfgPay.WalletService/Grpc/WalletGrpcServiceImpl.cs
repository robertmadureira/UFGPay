using Grpc.Core;
using Microsoft.Extensions.Logging;
using UfgPay.WalletService.Application.Interfaces;

namespace UfgPay.WalletService.Grpc;

/// <summary>
/// Estado em memória para simulação de indisponibilidade (Chaos Engineering) em apresentação.
/// </summary>
public class WalletChaosState
{
    private volatile bool _simulateOutage;

    public bool SimulateOutage
    {
        get => _simulateOutage;
        set => _simulateOutage = value;
    }
}

/// <summary>
/// Adaptador gRPC para o serviço de Carteira, Estorno, Extrato e Chaos Mode.
/// </summary>
public class WalletGrpcServiceImpl : WalletGrpcService.WalletGrpcServiceBase
{
    private readonly IWalletService _walletService;
    private readonly WalletChaosState _chaosState;
    private readonly ILogger<WalletGrpcServiceImpl> _logger;

    public WalletGrpcServiceImpl(
        IWalletService walletService,
        WalletChaosState chaosState,
        ILogger<WalletGrpcServiceImpl> logger)
    {
        _walletService = walletService;
        _chaosState = chaosState;
        _logger = logger;
    }

    private void EnsureServiceAvailable(string operationName)
    {
        if (_chaosState.SimulateOutage)
        {
            _logger.LogError("[CHAOS MODE - WalletService] Simulando queda total na operação {Operation}! Retornando StatusCode.Unavailable.", operationName);
            throw new RpcException(new Status(StatusCode.Unavailable, "WalletService indisponível (Simulação de Queda / Chaos Mode ativa)."));
        }
    }

    public override Task<WalletChaosResponse> SetChaosState(SetWalletChaosRequest request, ServerCallContext context)
    {
        _chaosState.SimulateOutage = request.SimulateOutage;
        _logger.LogWarning("[CHAOS MODE - WalletService] Estado atualizado -> SimulateOutage: {Outage}", _chaosState.SimulateOutage);
        return Task.FromResult(new WalletChaosResponse { SimulateOutage = _chaosState.SimulateOutage });
    }

    public override Task<WalletChaosResponse> GetChaosState(GetWalletChaosRequest request, ServerCallContext context)
    {
        return Task.FromResult(new WalletChaosResponse { SimulateOutage = _chaosState.SimulateOutage });
    }

    public override async Task<WalletOperationResponse> CreateAccount(CreateAccountRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(CreateAccount));
        _logger.LogInformation("[WalletGrpcServiceImpl.CreateAccount] Solicitação recebida para UserId: {UserId}", request.UserId);

        if (!Guid.TryParse(request.UserId, out var userId))
        {
            return new WalletOperationResponse { Sucesso = false, Mensagem = "ID de usuário inválido." };
        }

        var result = await _walletService.CreateAccountAsync(userId, context.CancellationToken);

        return new WalletOperationResponse
        {
            Sucesso = result.Sucesso,
            Mensagem = result.Mensagem,
            NovoSaldoCentavos = result.NovoSaldoCentavos
        };
    }

    public override async Task<BalanceResponse> GetBalance(GetBalanceRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(GetBalance));
        _logger.LogInformation("[WalletGrpcServiceImpl.GetBalance] Solicitação recebida para UserId: {UserId}", request.UserId);

        if (!Guid.TryParse(request.UserId, out var userId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "ID de usuário inválido."));
        }

        var balance = await _walletService.GetBalanceAsync(userId, context.CancellationToken);
        if (balance == null)
        {
            return new BalanceResponse
            {
                UserId = request.UserId,
                SaldoCentavos = 0,
                Bloqueada = false
            };
        }

        return new BalanceResponse
        {
            UserId = balance.UserId.ToString(),
            SaldoCentavos = balance.SaldoCentavos,
            Bloqueada = balance.Bloqueada
        };
    }

    public override async Task<WalletOperationResponse> DepositPix(DepositPixRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(DepositPix));
        _logger.LogInformation("[WalletGrpcServiceImpl.DepositPix] Solicitação de depósito para UserId: {UserId}, Valor: {Valor}",
            request.UserId, request.ValorCentavos);

        if (!Guid.TryParse(request.UserId, out var userId))
        {
            return new WalletOperationResponse { Sucesso = false, Mensagem = "ID de usuário inválido." };
        }

        var result = await _walletService.DepositPixAsync(userId, request.ValorCentavos, request.ChaveTransacao, context.CancellationToken);

        return new WalletOperationResponse
        {
            Sucesso = result.Sucesso,
            Mensagem = result.Mensagem,
            NovoSaldoCentavos = result.NovoSaldoCentavos,
            TransacaoId = result.TransacaoId?.ToString() ?? string.Empty
        };
    }

    public override async Task<WalletOperationResponse> DebitBalance(DebitBalanceRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(DebitBalance));
        _logger.LogInformation("[WalletGrpcServiceImpl.DebitBalance] Solicitação de débito para UserId: {UserId}, Valor: {Valor}, Descricao: {Descricao}",
            request.UserId, request.ValorCentavos, request.Descricao);

        if (!Guid.TryParse(request.UserId, out var userId))
        {
            return new WalletOperationResponse { Sucesso = false, Mensagem = "ID de usuário inválido." };
        }

        var result = await _walletService.DebitBalanceAsync(userId, request.ValorCentavos, request.Descricao, context.CancellationToken);

        return new WalletOperationResponse
        {
            Sucesso = result.Sucesso,
            Mensagem = result.Mensagem,
            NovoSaldoCentavos = result.NovoSaldoCentavos,
            TransacaoId = result.TransacaoId?.ToString() ?? string.Empty
        };
    }

    public override async Task<WalletOperationResponse> RefundBalance(RefundBalanceRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(RefundBalance));
        _logger.LogWarning("[WalletGrpcServiceImpl.RefundBalance] Solicitação de ESTORNO para UserId: {UserId}, Valor: {Valor}, Motivo: {Motivo}",
            request.UserId, request.ValorCentavos, request.Motivo);

        if (!Guid.TryParse(request.UserId, out var userId))
        {
            return new WalletOperationResponse { Sucesso = false, Mensagem = "ID de usuário inválido." };
        }

        var result = await _walletService.RefundBalanceAsync(userId, request.ValorCentavos, request.Motivo, context.CancellationToken);

        return new WalletOperationResponse
        {
            Sucesso = result.Sucesso,
            Mensagem = result.Mensagem,
            NovoSaldoCentavos = result.NovoSaldoCentavos,
            TransacaoId = result.TransacaoId?.ToString() ?? string.Empty
        };
    }

    public override async Task<StatementResponse> GetStatement(GetStatementRequest request, ServerCallContext context)
    {
        EnsureServiceAvailable(nameof(GetStatement));
        _logger.LogInformation("[WalletGrpcServiceImpl.GetStatement] Solicitação de extrato para UserId: {UserId}", request.UserId);

        if (!Guid.TryParse(request.UserId, out var userId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "ID de usuário inválido."));
        }

        var statement = await _walletService.GetStatementAsync(userId, request.Limite, context.CancellationToken);

        var response = new StatementResponse
        {
            UserId = statement.UserId.ToString(),
            SaldoAtualCentavos = statement.SaldoAtualCentavos
        };

        foreach (var item in statement.Transacoes)
        {
            response.Transacoes.Add(new StatementItemModel
            {
                Id = item.Id.ToString(),
                Tipo = item.Tipo,
                ValorCentavos = item.ValorCentavos,
                Descricao = item.Descricao,
                CriadoEm = item.CriadoEm.ToUniversalTime().ToString("O")
            });
        }

        return response;
    }
}
