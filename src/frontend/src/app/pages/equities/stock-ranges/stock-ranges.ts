import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ResultDates, StockForecast } from '../../../core/api/equities-api';
import { formatDay } from '../../../core/charts/scales';
import { Amounts } from '../../market/forecast-readings';
import { PriceRanges } from '../../market/price-ranges/price-ranges';
import { recordRows, resultsAhead, stockRanges } from '../event-readings';

const euro = (v: number, digits: number) => v.toLocaleString('de-DE', { minimumFractionDigits: digits, maximumFractionDigits: digits });

/** Kursspanne einer Aktie für die nächsten Wochen, samt Trefferquote. */
@Component({
  selector: 'ks-stock-ranges',
  imports: [MatIconModule, PriceRanges],
  templateUrl: './stock-ranges.html',
  styleUrl: './stock-ranges.scss',
})
export class StockRanges {
  readonly forecast = input.required<StockForecast>();
  /** Kurs in Euro am Tag `day`. */
  readonly price = input.required<number>();
  readonly day = input.required<string>();
  readonly results = input<ResultDates | null>(null);

  protected readonly ranges = computed(() => stockRanges(this.forecast(), this.price()));
  protected readonly amounts = computed<Amounts>(() => {
    const digits = this.price() < 20 ? 2 : 0;
    const one = (v: number) => `${euro(v, digits)}\u00a0€`;
    return { price: one, span: (low, high) => `${euro(low, digits)} bis ${one(high)}`, zone: (from, to) => `${from === null ? 'unter' : `${euro(from, digits)} bis`} ${one(to)}`, now: one(this.price()), note: '' };
  });
  protected readonly ahead = computed(() => resultsAhead(this.forecast(), this.results(), this.day()));
  protected readonly records = computed(() => recordRows(this.forecast()));
  protected readonly measured = computed(() => formatDay(this.forecast().measuredOn));
}
