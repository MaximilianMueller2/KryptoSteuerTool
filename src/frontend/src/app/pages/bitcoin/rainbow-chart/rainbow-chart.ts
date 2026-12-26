import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatUsdShort } from '../../../core/charts/scales';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { RAINBOW_BANDS, Range, fromIndex, lastIndex, rainbowBand, rainbowEdge } from '../bitcoin-readings';

/** So weit laufen die Bänder in die Zukunft. */
const AHEAD_DAYS = 365;

@Component({
  selector: 'ks-rainbow-chart',
  imports: [ChartCard, TimeChart],
  templateUrl: './rainbow-chart.html',
  styleUrl: './rainbow-chart.scss',
})
export class RainbowChart {
  readonly view = input.required<BitcoinView>();
  readonly range = input.required<Range>();

  protected readonly axis = formatUsdShort;
  protected readonly from = computed(() => fromIndex(this.view(), this.range()));
  protected readonly to = computed(() => lastIndex(this.view()) + (this.range() === '1' ? 90 : AHEAD_DAYS));
  protected readonly current = computed(() => rainbowBand(this.view(), lastIndex(this.view())));
  protected readonly reading = computed(() => `Der Kurs liegt im Band „${this.current()}“.`);
  protected readonly lines = computed(() => [{ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes }]);
  protected readonly areas = computed(() => {
    const edges = this.view().rainbow!.edges.map((_, e) => rainbowEdge(this.view(), e, this.to() + 1));
    return RAINBOW_BANDS.map((b, i) => ({ ...b, lower: edges[i], upper: edges[i + 1] }));
  });
  /** Von oben nach unten wie im Schaubild. */
  protected readonly bands = [...RAINBOW_BANDS].reverse();
  protected readonly note = computed(() => {
    const view = this.view();
    return (index: number) => rainbowBand(view, index);
  });
}
