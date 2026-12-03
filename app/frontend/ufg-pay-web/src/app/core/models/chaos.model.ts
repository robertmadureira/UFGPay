export interface ChaosState {
  campusOutage: boolean;
  campusVoucherFailure: boolean;
  walletOutage: boolean;
  mensagem: string;
}

export interface ChaosUpdatePayload {
  campusOutage: boolean;
  campusVoucherFailure: boolean;
  walletOutage: boolean;
}
