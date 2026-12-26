import { Component, computed, input, signal } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatPercent, formatUsdShort } from '../../../core/charts/scales';
import { Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { START_DAYS, align, rateReading } from '../bitcoin-readings';

@Component({
  selector: 'ks-fed-rate',
  imports: [ChartCard, TimeChart],
  templateUrl: './fed-rate.html',
  styleUrl: './fed-rate.scss',
})
export class FedRate {
  readonly view = input.required<BitcoinView>();

  protected readonly axis = formatUsdShort;
  protected readonly percent = (v: number) => formatPercent(v, 2);
  protected readonly reading = computed(() => rateReading(this.view()));
  protected readonly source = computed(() => this.view().sources.find((s) => s.id === 'fed-rate-upper'));
  protected readonly days = START_DAYS;
  /** Beide Schaubilder zeigen immer dieselbe Zeitspanne. */
  protected readonly choice = signal<Choice | null>(null);
  protected readonly rate = computed(() => [{ name: 'Fed Funds Rate (Obergrenze)', color: 'var(--ks-c1)', values: align(this.view(), this.view().fedRate, true), step: true }]);
  protected readonly overlay = computed(() => ({ name: 'Fed Funds Rate', values: this.rate()[0].values, start: this.view().start!, marks: this.view(), format: this.percent }));
  protected readonly price = computed(() => [{ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes }]);
}
