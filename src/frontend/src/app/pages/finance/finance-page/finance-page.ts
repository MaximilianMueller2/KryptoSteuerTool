import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, Subscription } from 'rxjs';
import { FinanceApi, SpendingView } from '../../../core/api/finance-api';
import { errorMessage } from '../../../core/api/ks-api';
import { StaleNotice } from '../../../core/freshness/stale-notice/stale-notice';
import { remembered } from '../../../core/live/remembered';
import { PageView, currentParts, grouped } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewPart } from '../../../core/navigation/view-part/view-part';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { OverviewStore } from '../../../core/stores/overview-store';
import { BankStep } from '../bank-step/bank-step';
import { Assignment } from '../category-list/category-list';
import { Dismissal, Regular } from '../regular/regular';
import { regularOf } from '../regular/regular-view';
import { Spending } from '../spending/spending';

/** Finanzplan: wohin das Geld geht. Grundlage sind die Bankkonten; ohne sie steht zuerst der Weg dorthin. */
@Component({
  selector: 'ks-finance-page',
  imports: [BankStep, MatIconModule, MatProgressBarModule, NextPage, Regular, Spending, StaleNotice, ViewPart],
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

  protected readonly regular = computed(() => (this.view() ? regularOf(this.view()!) : null));
  private readonly views = computed(() => grouped('Ausgaben', [
    { id: 'ausgaben', label: 'Wohin geht mein Geld?', question: 'Ausgaben je Monat und Kategorie' },
    ...(this.regular()?.any ? [{ id: 'regelmaessig', label: 'Was läuft regelmäßig?', question: 'Abos, Verträge und feste Kosten' }] : []),
  ] satisfies PageView[]));
  protected readonly parts = currentParts(this.views);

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
    this.run(this.api.assign(a.payment.id, a.category, a.all));
  }

  protected dismiss(d: Dismissal): void {
    this.run(this.api.dismiss(d.id, d.dismissed));
  }

  private run(action: Observable<unknown>): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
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
