import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatNumber } from '../../../core/charts/scales';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { Range, align, fearLabel, fromIndex, indexOf, lastIndex } from '../bitcoin-readings';

@Component({
  selector: 'ks-fear-greed',
  imports: [ChartCard, TimeChart],
  templateUrl: './fear-greed.html',
  styleUrl: './fear-greed.scss',
})
export class FearGreed {
  readonly view = input.required<BitcoinView>();
  readonly range = input.required<Range>();

  protected readonly label = fearLabel;
  protected readonly format = (v: number) => formatNumber(v);
  protected readonly domain: [number, number] = [0, 100];
  protected readonly guides = [{ name: 'Extreme Gier ab 75', value: 75 }, { name: 'Extreme Angst unter 25', value: 25 }];
  protected readonly source = computed(() => this.view().sources.find((s) => s.id === 'fear-greed'));
  protected readonly values = computed(() => this.view().fearGreed);
  protected readonly now = computed(() => this.values()[this.values().length - 1]);
  protected readonly reading = computed(() => `Heute ${formatNumber(this.now().value)} von 100: ${fearLabel(this.now().value)}.`);
  /** Vergleichswerte: gestern, vor einer Woche, vor einem Monat. */
  protected readonly before = computed(() =>
    [{ name: 'Gestern', days: 1 }, { name: 'Vor einer Woche', days: 7 }, { name: 'Vor einem Monat', days: 30 }].flatMap((b) => {
      const index = indexOf(this.view(), this.now().day) - b.days;
      const hit = this.values().find((v) => indexOf(this.view(), v.day) === index);
      return hit ? [{ name: b.name, value: hit.value }] : [];
    }));
  protected readonly lines = computed(() => [{ name: 'Fear & Greed', color: 'var(--ks-c1)', values: align(this.view(), this.values()), width: 1.5 }]);
  // Den Index gibt es erst seit 2018; davor bliebe das Schaubild leer.
  protected readonly from = computed(() => Math.max(fromIndex(this.view(), this.range()), indexOf(this.view(), this.values()[0].day)));
  protected readonly to = computed(() => lastIndex(this.view()));
}
