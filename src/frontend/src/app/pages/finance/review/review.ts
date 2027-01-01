import { DatePipe } from '@angular/common';
import { Component, computed, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { PaymentCategory, SpendingView } from '../../../core/api/finance-api';
import { BarPeriod, BarSeries, PeriodBars } from '../../../core/charts/period-bars/period-bars';
import { formatEur } from '../../../core/charts/scales';
import { euros, monthOf } from '../budget/budget-view';
import { CATEGORIES, titleOf, totalOf } from '../spending-view';
import { figuresOf, headlineOf, reviewOf, reviewable, yearOf } from './review-view';

/** Rückblick auf einen vollen Monat: ein Satz, drei Zahlen, das Jahr als Säulen und was anders war als sonst. */
@Component({ selector: 'ks-review', imports: [DatePipe, MatButtonModule, MatIconModule, PeriodBars, RouterLink], templateUrl: './review.html', styleUrl: './review.scss' })
export class Review {
  readonly view = input.required<SpendingView>();

  protected readonly eur = formatEur;
  protected readonly axis = euros;
  protected readonly monthOf = monthOf;
  protected readonly titleOf = titleOf;
  protected readonly labelOf = (id: PaymentCategory): string => CATEGORIES.find((c) => c.id === id)?.label ?? '';
  protected readonly series: BarSeries[] = [{ name: 'Übrig', color: 'var(--ks-c1)' }, { name: 'Gefehlt', color: 'var(--ks-low)' }];
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly own = signal<string | null>(null);
  protected readonly months = computed(() => reviewable(this.view()));
  protected readonly index = computed(() => (this.months().includes(this.own()!) ? this.months().indexOf(this.own()!) : this.months().length - 1));
  protected readonly older = computed(() => this.months()[this.index() - 1] ?? null);
  protected readonly newer = computed(() => this.months()[this.index() + 1] ?? null);
  protected readonly review = computed(() => (this.months().length ? reviewOf(this.view(), this.months()[this.index()]) : null));
  protected readonly headline = computed(() => this.review() && headlineOf(this.review()!));
  protected readonly figures = computed(() => (this.review() ? figuresOf(this.review()!) : []));
  /** Balken links und rechts vom Üblichen, alle im selben Maßstab. */
  protected readonly changes = computed(() => {
    const list = this.review()?.changes ?? [];
    const most = Math.max(1, ...list.map((c) => Math.abs(c.change)));
    return list.map((c) => ({ ...c, text: `${euros(Math.abs(c.change))} ${c.change > 0 ? 'mehr' : 'weniger'}`, width: (Math.abs(c.change) / most) * 50 }));
  });
  /** Zeilen unter „Was war anders?“. Daneben stehen gleich viele größte Ausgaben, damit beide Karten voll sind. */
  private readonly rows = computed(() => { const r = this.review(); return r ? r.changes.length + r.contracts.length : 0; });
  /** Ohne nennenswerte Unterschiede reicht links ein Satz; dann steht er über die ganze Breite. */
  protected readonly paired = computed(() => this.rows() >= 2);
  protected readonly largest = computed(() => this.review()?.largest.slice(0, this.paired() ? this.rows() : 5) ?? []);
  protected readonly bars = computed<BarPeriod[]>(() => yearOf(this.months(), this.months()[this.index()]).map((key) => {
    const m = this.view().months.find((x) => x.month === key)!;
    const left = m.income - totalOf(m);
    const [month, year] = monthOf(key).split(' ');
    return { key, label: month.slice(0, 3), sub: key.slice(5, 7) === '01' ? year : undefined, values: [Math.max(0, left), Math.min(0, left)], text: `${month} ${year}: ${left < 0 ? euros(-left) + ' zu wenig' : euros(left) + ' übrig'}` };
  }));
}
