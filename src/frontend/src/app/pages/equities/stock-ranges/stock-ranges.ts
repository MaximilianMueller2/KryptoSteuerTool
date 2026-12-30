import { Component, computed, input, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { ResultDates, StockForecast, StockRange } from '../../../core/api/equities-api';
import { formatDay } from '../../../core/charts/scales';
import { Amounts } from '../../market/forecast-readings';
import { PriceRanges } from '../../market/price-ranges/price-ranges';
import { recordRows, resultsAhead, stockRanges } from '../event-readings';

const euro = (v: number, digits: number) => v.toLocaleString('de-DE', { minimumFractionDigits: digits, maximumFractionDigits: digits });

/** Kursspanne einer Aktie für die nächsten Wochen, samt Trefferquote. */
@Component({
  selector: 'ks-stock-ranges',
  imports: [MatButtonToggleModule, MatIconModule, PriceRanges],
  templateUrl: './stock-ranges.html',
  styleUrl: './stock-ranges.scss',
})
export class StockRanges {
  readonly forecast = input.required<StockForecast>();
  /** Kurs in Euro am Tag `day`. */
  readonly price = input.required<number>();
  readonly day = input.required<string>();
  readonly results = input<ResultDates | null>(null);

  /** Spannen mit eingerechneter Korrektur der KI; leer, wenn keine zählt. */
  readonly corrected = input<StockRange[]>([]);

  protected readonly picked = signal<'app' | 'ai'>('ai');
  protected readonly withAi = computed(() => this.corrected().length > 0 && this.picked() === 'ai');
  protected readonly ranges = computed(() => stockRanges(this.forecast(), this.price(), this.withAi() ? this.corrected() : []));
  protected readonly amounts = computed<Amounts>(() => {
    const digits = this.price() < 20 ? 2 : 0;
    const one = (v: number) => `${euro(v, digits)}\u00a0€`;
    return { price: one, span: (low, high) => `${euro(low, digits)} bis ${one(high)}`, zone: (from, to) => `${from === null ? 'unter' : `${euro(from, digits)} bis`} ${one(to)}`, now: one(this.price()), note: '' };
  });
  protected readonly ahead = computed(() => resultsAhead(this.forecast(), this.results(), this.day()));
  protected readonly records = computed(() => recordRows(this.forecast()));
  protected readonly measured = computed(() => formatDay(this.forecast().measuredOn));
}
