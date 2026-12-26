import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatNumber, formatPercent, formatUsdShort } from '../../../core/charts/scales';
import { Overlay } from '../../../core/charts/cycle-overlay/cycle-overlay';
import { ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { START_DAYS, above, indexOf, multiplierReading, piReading, supportReading, trendReading } from '../bitcoin-readings';

/** Alles, was auf gleitenden Durchschnitten beruht: Trend, Bullenmarkt-Band, 2-Year MA Multiplier und Pi Cycle Top. */
@Component({
  selector: 'ks-trend-charts',
  imports: [ChartCard, TimeChart],
  templateUrl: './trend-charts.html',
  styleUrl: './trend-charts.scss',
})
export class TrendCharts {
  readonly view = input.required<BitcoinView>();

  protected readonly axis = formatUsdShort;
  protected readonly days = START_DAYS;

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

  private overlay(name: string, values: (number | null)[], more: Partial<Overlay> = {}): Overlay {
    return { name, values, start: this.view().start!, marks: this.view(), format: (v) => formatPercent(v, 0), guides: [{ name: 'auf dem Durchschnitt', value: 0 }], ...more };
  }
  protected readonly trendCycles = computed(() => this.overlay('Abstand des Kurses zum 200-Tage-Schnitt', above(this.view(), this.view().lines.day200)));
  protected readonly supportCycles = computed(() => this.overlay('Abstand des Kurses zum 20-Wochen-Schnitt', above(this.view(), this.view().lines.week20)));
  protected readonly multiplierCycles = computed(() => this.overlay('Kurs als Vielfaches des 2-Jahres-Schnitts', this.view().closes.map((c, i) => (this.view().lines.year2[i] ? c / this.view().lines.year2[i]! : null)),
    { format: (v) => `${formatNumber(v, 2)}-fach`, log: true, guides: [{ name: 'überhitzt', value: 5 }, { name: 'günstig', value: 1 }] }));
  protected readonly piCycles = computed(() => this.overlay('Schnelle Linie im Verhältnis zur langsamen', this.view().lines.pi111.map((v, i) => (v !== null && this.view().lines.pi350x2[i] ? (v / this.view().lines.pi350x2[i]!) * 100 : null)),
    { guides: [{ name: 'Signal für ein Hoch', value: 100 }] }));

  protected readonly trendText = computed(() => trendReading(this.view()));
  protected readonly supportText = computed(() => supportReading(this.view()));
  protected readonly multiplierText = computed(() => multiplierReading(this.view()));
  protected readonly piText = computed(() => piReading(this.view()));
}
