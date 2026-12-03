namespace UfgPay.Gateway.Application.DTOs;

// Auth DTOs
public record LoginRequest(string Matricula, string Senha);

public record RegisterRequest(
    string Matricula,
    string Nome,
    string Email,
    string Senha,
    string TipoVinculo
);

public record AuthResponseDto(
    bool Sucesso,
    string Token,
    string? UserId = null,
    string? Nome = null,
    string? Email = null,
    string? TipoVinculo = null,
    string? Mensagem = null
);

// Wallet & Statement DTOs
public record BalanceDto(Guid UserId, long SaldoCentavos, decimal SaldoReais, bool Bloqueada);

public record TopupPixRequest(long ValorCentavos, string? ChavePix = null);

public record TopupPixResponse(
    bool Sucesso,
    string Mensagem,
    long NovoSaldoCentavos,
    decimal NovoSaldoReais,
    string? TransacaoId = null
);

public record StatementItemResponseDto(
    string Id,
    string Tipo,
    long ValorCentavos,
    decimal ValorReais,
    string Descricao,
    string CriadoEm
);

public record StatementResponseDto(
    Guid UserId,
    long SaldoAtualCentavos,
    decimal SaldoAtualReais,
    decimal TotalDepositosReais,
    decimal TotalGastosReais,
    decimal TotalEstornosReais,
    List<StatementItemResponseDto> Transacoes
);

// Campus & Checkout DTOs
public record CampusServiceItemDto(
    string Id,
    string EstabelecimentoId,
    string Nome,
    long PrecoCentavos,
    decimal PrecoReais
);

public record CheckoutRequest(string ServicoId, long? ValorCentavos = null);

public record CheckoutResponse(
    bool Sucesso,
    string? PedidoId = null,
    string? CodigoVoucher = null,
    long? ValorCobradoCentavos = null,
    decimal? ValorCobradoReais = null,
    long? NovoSaldoCentavos = null,
    decimal? NovoSaldoReais = null,
    bool EstornoExecutado = false,
    string? Mensagem = null
);

// Chaos Engineering / Simulador de Resiliência DTOs
public record ChaosUpdateRequest(
    bool CampusOutage = false,
    bool CampusVoucherFailure = false,
    bool WalletOutage = false
);

public record ChaosStateDto(
    bool CampusOutage,
    bool CampusVoucherFailure,
    bool WalletOutage,
    string Mensagem
);
