import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { ChaosState, ChaosUpdatePayload } from '../models/chaos.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class ChaosService {
  private readonly http = inject(HttpClient);
  private readonly API_URL = `${environment.apiUrl}/api/v1/chaos`;

  private readonly _state = signal<ChaosState>({
    campusOutage: false,
    campusVoucherFailure: false,
    walletOutage: false,
    mensagem: 'Todos os microsserviços operando normalmente.'
  });

  public readonly state = this._state.asReadonly();
  public readonly isUpdating = signal<boolean>(false);

  public readonly isAnyFaultActive = computed(() => {
    const s = this._state();
    return s.campusOutage || s.campusVoucherFailure || s.walletOutage;
  });

  public loadStatus(): Observable<ChaosState> {
    return this.http.get<ChaosState>(this.API_URL).pipe(
      tap(res => this._state.set(res))
    );
  }

  public updateStatus(payload: ChaosUpdatePayload): Observable<ChaosState> {
    this.isUpdating.set(true);
    return this.http.post<ChaosState>(this.API_URL, payload).pipe(
      tap({
        next: (res) => {
          this._state.set(res);
          this.isUpdating.set(false);
        },
        error: () => this.isUpdating.set(false)
      })
    );
  }

  public resetAll(): Observable<ChaosState> {
    this.isUpdating.set(true);
    return this.http.post<ChaosState>(`${this.API_URL}/reset`, {}).pipe(
      tap({
        next: (res) => {
          this._state.set(res);
          this.isUpdating.set(false);
        },
        error: () => this.isUpdating.set(false)
      })
    );
  }
}
