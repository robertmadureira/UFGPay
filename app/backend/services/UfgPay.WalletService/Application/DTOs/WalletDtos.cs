namespace UfgPay.WalletService.Application.DTOs;

public record BalanceResultDto(
    Guid UserId,
    long SaldoCentavos,
    bool Bloqueada
);

public record OperationResultDto(
    bool Sucesso,
    string Mensagem,
    long NovoSaldoCentavos,
    Guid? TransacaoId = null
);

public record StatementItemDto(
    Guid Id,
    string Tipo,
    long ValorCentavos,
    string Descricao,
    DateTime CriadoEm
);

public record StatementResultDto(
    Guid UserId,
    long SaldoAtualCentavos,
    List<StatementItemDto> Transacoes
);
