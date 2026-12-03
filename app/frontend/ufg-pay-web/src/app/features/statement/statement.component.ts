import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { RouterModule } from '@angular/router';
import { WalletService } from '../../core/services/wallet.service';
import { StatementItem } from '../../core/models/wallet.model';
import { BrlCurrencyPipe } from '../../shared/pipes/brl-currency.pipe';
import { NotificationService } from '../../core/services/notification.service';

export type StatementFilter = 'TODOS' | 'DEPOSITO_PIX' | 'DEBITO_CONSUMO' | 'ESTORNO';

@Component({
  selector: 'app-statement',
  standalone: true,
  imports: [CommonModule, RouterModule, DatePipe, BrlCurrencyPipe],
  templateUrl: './statement.component.html',
  styleUrls: ['./statement.component.scss']
})
export class StatementComponent implements OnInit {
  public readonly walletService = inject(WalletService);
  private readonly notificationService = inject(NotificationService);

  public readonly selectedFilter = signal<StatementFilter>('TODOS');

  public readonly filteredTransactions = computed<StatementItem[]>(() => {
    const items = this.walletService.statement()?.transacoes ?? [];
    const filter = this.selectedFilter();
    if (filter === 'TODOS') {
      return items;
    }
    return items.filter(t => t.tipo === filter);
  });

  ngOnInit(): void {
    this.walletService.loadStatement(50, false).subscribe();
  }

  public setFilter(filter: StatementFilter): void {
    this.selectedFilter.set(filter);
  }

  public onRefresh(): void {
    this.walletService.loadStatement(50, true).subscribe({
      next: () => this.notificationService.info('Extrato sincronizado diretamente com o banco Cloud SQL.', 'Extrato Atualizado')
    });
  }

  public isCredit(tipo: string): boolean {
    return tipo === 'DEPOSITO_PIX' || tipo === 'ESTORNO';
  }

  public getBadgeLabel(tipo: string): string {
    switch (tipo) {
      case 'DEPOSITO_PIX':
        return 'Entrada PIX';
      case 'DEBITO_CONSUMO':
        return 'Consumo Campus';
      case 'ESTORNO':
        return 'Estorno Saga';
      default:
        return tipo;
    }
  }
}
