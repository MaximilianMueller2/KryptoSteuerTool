import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Subscription } from 'rxjs';
import { BudgetView, FinanceApi } from '../../../core/api/finance-api';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { formatEur } from '../../../core/charts/scales';
import { followUp } from '../../../core/live/follow-up';
import { remembered } from '../../../core/live/remembered';
import { PageInfo } from '../../../core/navigation/page-info/page-info';
import { parseAmount } from '../amount';
import { dayIn } from '../wealth-classes';
import { durationOf, reachOf, usableOf, yearAgo } from './reach-view';

/** „Wie lange reicht dein Geld?“: das verfügbare Vermögen, gemessen an den eigenen Ausgaben. Ohne Bankkonto fragt die Karte nach einer ungefähren Summe. */
@Component({
  selector: 'ks-wealth-reach',
  imports: [FormsModule, MatFormFieldModule, MatInputModule, MatProgressBarModule, PageInfo, RouterLink],
  templateUrl: './wealth-reach.html',
  styleUrl: './wealth-reach.scss',
})
export class WealthReach {
  readonly view = input.required<WealthView>();
  readonly history = input<WealthHistoryView | null>(null);

  /** Derselbe Stand wie im Finanzplan, damit beide Seiten dieselben Ausgaben nennen. */
  private readonly plan = remembered<BudgetView>('finance-plan');
  protected readonly loading = signal(this.plan() === null);
  protected readonly measured = computed(() => this.plan()?.costs ?? null);
  /** Eigene Angabe, nur solange die App offen ist. */
  protected readonly stated = remembered<string>('wealth-reach-costs');
  private readonly typed = computed(() => parseAmount(this.stated() ?? ''));
  protected readonly bad = computed(() => !!this.stated()?.trim() && !this.typed());
  protected readonly costs = computed(() => this.measured() ?? this.typed());

  protected readonly visible = computed(() => usableOf(this.view()) > 0);
  protected readonly reach = computed(() => reachOf(this.view(), this.costs(), dayIn(this.view().atUtc)));
  protected readonly before = computed(() => yearAgo(this.history(), this.view(), this.costs()));
  protected readonly duration = durationOf;
  protected readonly eur = (v: number): string => formatEur(Math.round(v)).replace(',00', '');

  constructor() {
    const api = inject(FinanceApi);
    const take = followUp<BudgetView | null>((b) => !!b?.refreshing, () => api.plan(), (b) => { this.plan.set(b); this.loading.set(false); });
    // Fehlt der Finanzplan, bleibt der letzte Stand oder die eigene Angabe.
    const request: Subscription = api.plan().subscribe({ next: take, error: () => this.loading.set(false) });
    inject(DestroyRef).onDestroy(() => request.unsubscribe());
  }
}
