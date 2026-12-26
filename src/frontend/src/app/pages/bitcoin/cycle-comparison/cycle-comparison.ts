import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { CycleOverlay, Overlay } from '../../../core/charts/cycle-overlay/cycle-overlay';
import { daysBetween, formatNumber } from '../../../core/charts/scales';
import { ChartCard } from '../chart-card/chart-card';

@Component({
  selector: 'ks-cycle-comparison',
  imports: [ChartCard, CycleOverlay],
  templateUrl: './cycle-comparison.html',
  styleUrl: './cycle-comparison.scss',
})
export class CycleComparison {
  readonly view = input.required<BitcoinView>();

  protected readonly overlay = computed<Overlay>(() => ({
    name: 'Kurs', values: this.view().closes, start: this.view().start!, marks: this.view(), relative: true, log: true,
    format: (v) => `${formatNumber(v, v < 10 ? 2 : 0)}-fach`, axis: (v) => `${v.toLocaleString('de-DE', { maximumSignificantDigits: 2 })}-fach`,
  }));

  /** Abstände der bisherigen Zyklen. */
  protected readonly rows = computed(() => {
    const v = this.view();
    return v.extremes.flatMap((e, i) => {
      const halving = v.halvings.filter((h) => h < e.day).pop();
      if (!e.isTop || !halving) return [];
      const low = v.extremes[i + 1];
      return [{
        year: e.day.slice(0, 4), open: !e.confirmed || !low?.confirmed, toTop: daysBetween(halving, e.day), toLow: low ? daysBetween(e.day, low.day) : null,
        drop: low ? Math.round((1 - low.price / e.price) * 100) : null,
      }];
    });
  });
}
