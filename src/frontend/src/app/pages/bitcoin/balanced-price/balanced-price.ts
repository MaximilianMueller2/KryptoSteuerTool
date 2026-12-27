import { Component, computed, input, signal } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatNumber, formatUsdShort } from '../../../core/charts/scales';
import { ChartLine, Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { START_DAYS, balancedLows, balancedReading, ratioTo } from '../bitcoin-readings';
import { ChartCard } from '../chart-card/chart-card';

/** Balanced Price und Terminal Price: Kurse aus der Blockchain, an denen frühere Bear und Bull Markets endeten. */
@Component({
  selector: 'ks-balanced-price',
  imports: [ChartCard, TimeChart],
  templateUrl: './balanced-price.html',
  styleUrl: './balanced-price.scss',
})
export class BalancedPrice {
  readonly view = input.required<BitcoinView>();

  protected readonly axis = formatUsdShort;
  protected readonly days = START_DAYS;
  protected readonly choice = signal<Choice | null>(null);
  protected readonly times = (v: number) => `${formatNumber(v, 2)}-fach`;
  protected readonly guides = [{ name: 'Kurs = Balanced Price', value: 1 }];
  protected readonly source = computed(() => this.view().sources.find((s) => s.id === 'btc-balanced-price'));
  protected readonly lines = computed<ChartLine[]>(() => [
    { name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes, width: 1.5 },
    { name: 'Balanced Price', color: 'var(--ks-c3)', values: this.view().lines.balanced },
    { name: 'Terminal Price', color: 'var(--ks-c2)', values: this.view().lines.terminal },
  ]);
  private readonly ratio = computed(() => ratioTo(this.view(), this.view().lines.balanced));
  protected readonly ratioLines = computed<ChartLine[]>(() => [{ name: 'Kurs / Balanced Price', color: 'var(--ks-c1)', values: this.ratio() }]);
  protected readonly reading = computed(() => balancedReading(this.view(), this.ratio()));
  protected readonly lows = computed(() => balancedLows(this.view(), this.ratio()));
  protected readonly overlay = computed(() => ({ name: 'Kurs / Balanced Price', values: this.ratio(), start: this.view().start!, marks: this.view(), format: this.times, log: true, guides: this.guides }));
}
