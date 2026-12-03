import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ChaosService } from '../../../core/services/chaos.service';
import { NotificationService } from '../../../core/services/notification.service';

@Component({
  selector: 'app-chaos-panel',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './chaos-panel.component.html',
  styleUrls: ['./chaos-panel.component.scss']
})
export class ChaosPanelComponent implements OnInit {
  public readonly chaosService = inject(ChaosService);
  private readonly notificationService = inject(NotificationService);

  public readonly isOpen = signal<boolean>(false);

  ngOnInit(): void {
    this.chaosService.loadStatus().subscribe({ error: () => {} });
  }

  public toggleDrawer(): void {
    const nextState = !this.isOpen();
    this.isOpen.set(nextState);
    if (nextState) {
      this.chaosService.loadStatus().subscribe({ error: () => {} });
    }
  }

  public toggleCampusOutage(): void {
    const curr = this.chaosService.state();
    this.chaosService.updateStatus({
      campusOutage: !curr.campusOutage,
      campusVoucherFailure: curr.campusVoucherFailure,
      walletOutage: curr.walletOutage
    }).subscribe(res => {
      this.notificationService.info(res.mensagem, 'Simulador de Resiliência');
    });
  }

  public toggleVoucherFailure(): void {
    const curr = this.chaosService.state();
    this.chaosService.updateStatus({
      campusOutage: curr.campusOutage,
      campusVoucherFailure: !curr.campusVoucherFailure,
      walletOutage: curr.walletOutage
    }).subscribe(res => {
      this.notificationService.info(res.mensagem, 'Simulador de Resiliência');
    });
  }

  public toggleWalletOutage(): void {
    const curr = this.chaosService.state();
    this.chaosService.updateStatus({
      campusOutage: curr.campusOutage,
      campusVoucherFailure: curr.campusVoucherFailure,
      walletOutage: !curr.walletOutage
    }).subscribe(res => {
      this.notificationService.info(res.mensagem, 'Simulador de Resiliência');
    });
  }

  public resetAll(): void {
    this.chaosService.resetAll().subscribe(() => {
      this.notificationService.success('Todos os microsserviços restaurados para operação normal!', 'Sistema Restaurado');
    });
  }
}
