import { DatePipe } from '@angular/common';
import { Component, computed, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { SpendingView } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';
import { monthOf } from '../budget/budget-view';
import { titleOf } from '../spending-view';
import { reviewOf, reviewable } from './review-view';

/** Rückblick auf einen vollen Monat: was übrig blieb und was anders war als sonst. */
@Component({ selector: 'ks-review', imports: [DatePipe, MatButtonModule, MatIconModule, RouterLink], templateUrl: './review.html', styleUrl: './review.scss' })
export class Review {
  readonly view = input.required<SpendingView>();

  protected readonly eur = formatEur;
  protected readonly monthOf = monthOf;
  protected readonly titleOf = titleOf;
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly own = signal<string | null>(null);

  private readonly months = computed(() => reviewable(this.view()));
  private readonly index = computed(() => (this.months().includes(this.own() ?? '') ? this.months().indexOf(this.own()!) : this.months().length - 1));
  protected readonly older = computed(() => this.months()[this.index() - 1] ?? null);
  protected readonly newer = computed(() => this.months()[this.index() + 1] ?? null);
  protected readonly review = computed(() => (this.months().length ? reviewOf(this.view(), this.months()[this.index()]) : null));
  protected readonly bars = computed(() => {
    const r = this.review()!;
    const most = Math.max(r.income, r.spent, 1);
    return [
      { name: 'Eingenommen', value: r.income, width: (r.income / most) * 100, color: 'var(--ks-c1)' },
      { name: 'Ausgegeben', value: r.spent, width: (Math.max(0, r.spent) / most) * 100, color: 'var(--ks-c2)' },
    ];
  });
}
