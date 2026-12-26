import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatPercent, formatUsdShort } from '../../../core/charts/scales';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { Range, align, fromIndex, lastIndex, rateReading } from '../bitcoin-readings';

@Component({
  selector: 'ks-fed-rate',
  imports: [ChartCard, TimeChart],
  templateUrl: './fed-rate.html',
  styleUrl: './fed-rate.scss',
})
export class FedRate {
  readonly view = input.required<BitcoinView>();
  readonly range = input.required<Range>();

  protected readonly axis = formatUsdShort;
  protected readonly percent = (v: number) => formatPercent(v, 2);
  protected readonly reading = computed(() => rateReading(this.view()));
  protected readonly source = computed(() => this.view().sources.find((s) => s.id === 'fed-rate-upper'));
  protected readonly from = computed(() => fromIndex(this.view(), this.range()));
  protected readonly to = computed(() => lastIndex(this.view()));
  protected readonly rate = computed(() => [{ name: 'Leitzins (Obergrenze)', color: 'var(--ks-c1)', values: align(this.view(), this.view().fedRate, true), step: true }]);
  protected readonly price = computed(() => [{ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes }]);
}
