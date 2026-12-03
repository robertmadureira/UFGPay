export interface WalletBalance {
  userId: string;
  saldoCentavos: number;
  saldoReais: number;
  bloqueada: boolean;
}

export interface TopupPixRequestPayload {
  valorCentavos: number;
  chavePix?: string;
}

export interface TopupPixResponsePayload {
  sucesso: boolean;
  mensagem: string;
  novoSaldoCentavos: number;
  novoSaldoReais: number;
  transacaoId?: string;
}

export interface StatementItem {
  id: string;
  tipo: 'DEPOSITO_PIX' | 'DEBITO_CONSUMO' | 'ESTORNO' | string;
  valorCentavos: number;
  valorReais: number;
  descricao: string;
  criadoEm: string;
}

export interface WalletStatement {
  userId: string;
  saldoAtualCentavos: number;
  saldoAtualReais: number;
  totalDepositosReais: number;
  totalGastosReais: number;
  totalEstornosReais: number;
  transacoes: StatementItem[];
}
