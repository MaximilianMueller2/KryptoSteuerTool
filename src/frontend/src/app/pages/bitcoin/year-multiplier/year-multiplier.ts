import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { Overlay } from '../../../core/charts/cycle-overlay/cycle-overlay';
import { formatNumber, formatUsdShort } from '../../../core/charts/scales';
import { ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { START_DAYS, multiplierReading, ratioTo } from '../bitcoin-readings';
import { ChartCard } from '../chart-card/chart-card';

/** 2-Year MA Multiplier: der Kurs gegen seinen Durchschnitt der letzten zwei Jahre und dessen Fünffaches. */
@Component({
  selector: 'ks-year-multiplier',
  imports: [ChartCard, TimeChart],
  templateUrl: './year-multiplier.html',
  styleUrl: './year-multiplier.scss',
})
export class YearMultiplier {
  readonly view = input.required<BitcoinView>();

  protected readonly axis = formatUsdShort;
  protected readonly days = START_DAYS;
  protected readonly reading = computed(() => multiplierReading(this.view()));
  protected readonly lines = computed<ChartLine[]>(() => [
    { name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes, width: 1.5 },
    { name: '2-Year MA', color: 'var(--ks-c3)', values: this.view().lines.year2 },
    { name: '2-Year MA × 5', color: 'var(--ks-c2)', values: this.view().lines.year2x5 },
  ]);
  protected readonly overlay = computed<Overlay>(() => ({
    name: 'Kurs als Vielfaches des 2-Year MA', values: ratioTo(this.view(), this.view().lines.year2), start: this.view().start!, marks: this.view(),
    format: (v) => `${formatNumber(v, 2)}-fach`, log: true, guides: [{ name: 'überhitzt', value: 5 }, { name: 'günstig', value: 1 }],
  }));
}
