import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatUsdShort } from '../../../core/charts/scales';
import { ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { Range, fromIndex, indexOf, lastIndex, multiplierReading, piReading, supportReading, trendReading } from '../bitcoin-readings';

/** Alles, was auf gleitenden Durchschnitten beruht: Trend, Bullenmarkt-Band, 2-Year MA Multiplier und Pi Cycle Top. */
@Component({
  selector: 'ks-trend-charts',
  imports: [ChartCard, TimeChart],
  templateUrl: './trend-charts.html',
  styleUrl: './trend-charts.scss',
})
export class TrendCharts {
  readonly view = input.required<BitcoinView>();
  readonly range = input.required<Range>();

  protected readonly axis = formatUsdShort;
  protected readonly from = computed(() => fromIndex(this.view(), this.range()));
  protected readonly to = computed(() => lastIndex(this.view()));

  private readonly price = computed<ChartLine>(() => ({ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes, width: 1.5 }));
  protected readonly trend = computed<ChartLine[]>(() => [
    this.price(),
    { name: '50 Tage', color: 'var(--ks-c1)', values: this.view().lines.day50 },
    { name: '200 Tage', color: 'var(--ks-c2)', values: this.view().lines.day200 },
    { name: '200 Wochen', color: 'var(--ks-c3)', values: this.view().lines.week200 },
  ]);
  protected readonly support = computed<ChartLine[]>(() => [
    this.price(),
    { name: '20 Wochen (einfach)', color: 'var(--ks-c1)', values: this.view().lines.week20 },
    { name: '21 Wochen (exponentiell)', color: 'var(--ks-c2)', values: this.view().lines.week21 },
  ]);
  protected readonly supportBand = computed(() => {
    const { week20, week21 } = this.view().lines;
    const pick = (f: (...n: number[]) => number) => week20.map((v, i) => (v === null || week21[i] === null ? null : f(v, week21[i])));
    return [{ name: 'Band', color: 'color-mix(in srgb, var(--ks-c1) 40%, transparent)', lower: pick(Math.min), upper: pick(Math.max) }];
  });
  protected readonly multiplier = computed<ChartLine[]>(() => [
    this.price(),
    { name: '2-Jahres-Schnitt', color: 'var(--ks-c3)', values: this.view().lines.year2 },
    { name: '2-Jahres-Schnitt × 5', color: 'var(--ks-c2)', values: this.view().lines.year2x5 },
  ]);
  protected readonly pi = computed<ChartLine[]>(() => [
    this.price(),
    { name: '111 Tage', color: 'var(--ks-c2)', values: this.view().lines.pi111 },
    { name: '350 Tage × 2', color: 'var(--ks-c1)', values: this.view().lines.pi350x2 },
  ]);
  protected readonly piMarks = computed(() =>
    this.view().piCrosses.map((day) => {
      const index = indexOf(this.view(), day);
      return { index, value: this.view().closes[index], label: `Signal ${day.slice(0, 4)}`, top: true };
    }));

  protected readonly trendText = computed(() => trendReading(this.view()));
  protected readonly supportText = computed(() => supportReading(this.view()));
  protected readonly multiplierText = computed(() => multiplierReading(this.view()));
  protected readonly piText = computed(() => piReading(this.view()));
}
