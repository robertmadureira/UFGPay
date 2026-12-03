export interface CampusServiceItem {
  id: string;
  estabelecimentoId: string;
  nome: string;
  precoCentavos: number;
  precoReais: number;
}

export interface CheckoutRequestPayload {
  servicoId: string;
}

export interface CheckoutResponsePayload {
  sucesso: boolean;
  pedidoId?: string;
  codigoVoucher?: string;
  valorCobradoCentavos?: number;
  valorCobradoReais?: number;
  novoSaldoCentavos?: number;
  novoSaldoReais?: number;
  estornoExecutado?: boolean;
  mensagem?: string;
}
