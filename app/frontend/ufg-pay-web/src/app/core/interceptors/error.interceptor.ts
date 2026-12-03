import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';
import { NotificationService } from '../services/notification.service';

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const notificationService = inject(NotificationService);

  // Evita exibir toasts automáticos para polling silencioso do status do Chaos Mode
  const isSilentChaosCheck = req.method === 'GET' && req.url.includes('/api/v1/chaos');

  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      if (isSilentChaosCheck) {
        return throwError(() => error);
      }

      if (error.status === 401 && !req.url.includes('/auth/login')) {
        notificationService.error('Sessão expirada ou não autorizada. Faça login novamente.', '401 Não Autorizado');
        authService.logout();
        return throwError(() => error);
      }

      if (error.status === 503) {
        const msg = error.error?.mensagem
          || 'Microsserviço temporariamente indisponível após 3 tentativas automáticas de reconexão (Retry).';

        if (error.error?.estornoExecutado) {
          notificationService.warning(msg, '503 Saga de Estorno Executada');
        } else {
          notificationService.warning(msg, '503 Tolerância a Falhas Ativada');
        }
        return throwError(() => error);
      }

      let errorMessage = 'Ocorreu um erro inesperado na comunicação com o servidor.';
      if (error.error?.mensagem) {
        errorMessage = error.error.mensagem;
      } else if (error.error?.erros && Array.isArray(error.error.erros)) {
        errorMessage = error.error.erros.join(' | ');
      }

      const statusTitle = error.status ? `Erro ${error.status}` : 'Falha de Rede';
      notificationService.error(errorMessage, statusTitle);
      return throwError(() => error);
    })
  );
};
