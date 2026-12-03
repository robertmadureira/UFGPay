import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { TopupPixRequestPayload, TopupPixResponsePayload, WalletBalance, WalletStatement } from '../models/wallet.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class WalletService {
  private readonly http = inject(HttpClient);
  private readonly API_URL = `${environment.apiUrl}/api/v1/wallet`;

  private readonly _balance = signal<WalletBalance | null>(null);
  public readonly balance = this._balance.asReadonly();

  private readonly _statement = signal<WalletStatement | null>(null);
  public readonly statement = this._statement.asReadonly();

  public readonly isLoading = signal<boolean>(false);
  public readonly isStatementLoading = signal<boolean>(false);

  public loadBalance(refresh = false): Observable<WalletBalance> {
    this.isLoading.set(true);
    const query = refresh ? '?refresh=true' : '';
    return this.http.get<WalletBalance>(`${this.API_URL}/balance${query}`).pipe(
      tap({
        next: (data) => {
          this._balance.set(data);
          this.isLoading.set(false);
        },
        error: () => this.isLoading.set(false)
      })
    );
  }

  public loadStatement(limite = 50, refresh = false): Observable<WalletStatement> {
    this.isStatementLoading.set(true);
    const params = `?limite=${limite}${refresh ? '&refresh=true' : ''}`;
    return this.http.get<WalletStatement>(`${this.API_URL}/statement${params}`).pipe(
      tap({
        next: (data) => {
          this._statement.set(data);
          this._balance.update(curr => curr ? {
            ...curr,
            saldoCentavos: data.saldoAtualCentavos,
            saldoReais: data.saldoAtualReais
          } : {
            userId: data.userId,
            saldoCentavos: data.saldoAtualCentavos,
            saldoReais: data.saldoAtualReais,
            bloqueada: false
          });
          this.isStatementLoading.set(false);
        },
        error: () => this.isStatementLoading.set(false)
      })
    );
  }

  public topupPix(payload: TopupPixRequestPayload): Observable<TopupPixResponsePayload> {
    return this.http.post<TopupPixResponsePayload>(`${this.API_URL}/topup-pix`, payload).pipe(
      tap(res => {
        if (res.sucesso) {
          this._balance.update(current => current ? {
            ...current,
            saldoCentavos: res.novoSaldoCentavos,
            saldoReais: res.novoSaldoReais
          } : null);
        }
      })
    );
  }

  public updateBalanceManually(novoSaldoCentavos: number, novoSaldoReais: number): void {
    this._balance.update(current => current ? {
      ...current,
      saldoCentavos: novoSaldoCentavos,
      saldoReais: novoSaldoReais
    } : null);
  }
}
