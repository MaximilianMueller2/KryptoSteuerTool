import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatNumber } from '../../../core/charts/scales';
import { cycleYears } from '../bitcoin-readings';

/** Kursveränderung je Kalenderjahr, eine Karte je Jahr des Vierjahreszyklus. */
@Component({
  selector: 'ks-cycle-years',
  templateUrl: './cycle-years.html',
  styleUrl: './cycle-years.scss',
})
export class CycleYearCards {
  readonly view = input.required<BitcoinView>();
  protected readonly quarters = computed(() => cycleYears(this.view()).map((q) => ({
    ...q, years: q.years.map((y) => ({ ...y, up: y.change >= 0, text: `${y.change < 0 ? '−' : '+'}${formatNumber(Math.abs(y.change))} %` })),
  })));
}
