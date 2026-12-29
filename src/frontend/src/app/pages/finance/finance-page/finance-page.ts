import { Component, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Subscription } from 'rxjs';
import { FinanceApi, SpendingView } from '../../../core/api/finance-api';
import { errorMessage } from '../../../core/api/ks-api';
import { StaleNotice } from '../../../core/freshness/stale-notice/stale-notice';
import { remembered } from '../../../core/live/remembered';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { OverviewStore } from '../../../core/stores/overview-store';
import { BankStep } from '../bank-step/bank-step';
import { Assignment } from '../category-list/category-list';
import { Spending } from '../spending/spending';

/** Finanzplan: wohin das Geld geht. Grundlage sind die Bankkonten; ohne sie steht zuerst der Weg dorthin. */
@Component({
  selector: 'ks-finance-page',
  imports: [BankStep, MatIconModule, MatProgressBarModule, NextPage, Spending, StaleNotice],
  templateUrl: './finance-page.html',
})
export class FinancePage {
  private readonly api = inject(FinanceApi);
  private readonly connections = inject(ConnectionStore);
  protected readonly store = inject(OverviewStore);

  protected readonly view = remembered<SpendingView>('spending');
  protected readonly state = signal<'loading' | 'ready' | 'failed'>(this.view() ? 'ready' : 'loading');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly loadError = signal<string | null>(null);
  protected readonly problem = () => this.error() ?? this.loadError();
  private request?: Subscription;

  constructor() {
    this.load();
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
    // Der automatische Abruf ist fertig: neue Umsätze berücksichtigen.
    let seen = this.connections.finished();
    effect(() => {
      const finished = this.connections.finished();
      if (finished === seen) return;
      seen = finished;
      untracked(() => this.load());
    });
  }

  private load(): void {
    this.request?.unsubscribe();
    this.request = this.api.spending().subscribe({
      next: (v) => {
        this.view.set(v);
        this.state.set('ready');
        this.loadError.set(null);
      },
      error: (e: unknown) => {
        this.state.set('failed');
        this.loadError.set(errorMessage(e));
      },
    });
  }

  protected assign(a: Assignment): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.assign(a.payment.id, a.category, a.all).subscribe({
      next: () => {
        this.busy.set(false);
        this.load();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
