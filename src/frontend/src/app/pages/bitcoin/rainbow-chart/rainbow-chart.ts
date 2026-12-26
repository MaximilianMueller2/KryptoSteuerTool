import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatNumber, formatUsdShort } from '../../../core/charts/scales';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { RAINBOW_BANDS, START_DAYS, lastIndex, rainbowBand, rainbowEdge, rainbowPositions } from '../bitcoin-readings';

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

  protected readonly axis = formatUsdShort;
  protected readonly days = START_DAYS;
  protected readonly last = computed(() => lastIndex(this.view()) + AHEAD_DAYS);
  protected readonly current = computed(() => rainbowBand(this.view(), lastIndex(this.view())));
  protected readonly reading = computed(() => `Der Kurs liegt im Band „${this.current()}“.`);
  protected readonly overlay = computed(() => ({
    name: 'Lage im Regenbogen (0 = unterer Rand, 100 = oberer Rand)', values: rainbowPositions(this.view()), start: this.view().start!, marks: this.view(), format: (v: number) => formatNumber(v),
  }));
  protected readonly lines = computed(() => [{ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes }]);
  protected readonly areas = computed(() => {
    const edges = this.view().rainbow!.edges.map((_, e) => rainbowEdge(this.view(), e, this.last() + 1));
    return RAINBOW_BANDS.map((b, i) => ({ ...b, lower: edges[i], upper: edges[i + 1] }));
  });
  /** Von oben nach unten wie im Schaubild. */
  protected readonly bands = [...RAINBOW_BANDS].reverse();
  protected readonly note = computed(() => {
    const view = this.view();
    return (index: number) => rainbowBand(view, index);
  });
}
