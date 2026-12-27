import { Component, computed, input, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatDay, formatMonth, formatNumber } from '../../../core/charts/scales';
import { ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { RateEvent, averageRoi, rateEvents, roiAfter } from '../fed-readings';

const COLORS = ['var(--ks-c1)', 'var(--ks-c2)', 'var(--ks-c3)', 'var(--ks-c4)'];
const WORD: Record<RateEvent, string> = { midterm: 'der September-Erhöhung', firstHike: 'der ersten Erhöhung', firstCut: 'der ersten Senkung' };

/** Verlauf von Bitcoin nach vergleichbaren Zinsschritten der US-Notenbank, übereinandergelegt. */
@Component({
  selector: 'ks-hike-roi',
  imports: [ChartCard, MatButtonToggleModule, TimeChart],
  templateUrl: './hike-roi.html',
  styleUrl: './hike-roi.scss',
})
export class HikeRoi {
  readonly view = input.required<BitcoinView>();

  protected readonly kind = signal<RateEvent>('midterm');
  protected readonly length = signal(365);
  protected readonly smooth = signal(1);
  protected readonly log = signal(true);
  protected readonly lengths = [{ days: 90, name: '90 Tage' }, { days: 180, name: '180 Tage' }, { days: 365, name: '1 Jahr' }, { days: 730, name: '2 Jahre' }];

  protected readonly times = (v: number) => `${formatNumber(v, 2)}-fach`;
  protected readonly guides = [{ name: 'Start', value: 1, end: true }];
  private readonly roi = computed(() => roiAfter(this.view(), rateEvents(this.view().fedRate, this.kind()), this.length(), this.smooth()));
  private readonly average = computed(() => averageRoi(this.roi()));
  protected readonly lines = computed<ChartLine[]>(() => {
    const past = this.roi().filter((r) => !r.running);
    return [
      ...this.roi().filter((r) => r.running).map((r) => ({ name: `Seit ${formatMonth(r.day)}`, color: 'var(--ks-price)', values: r.values, width: 3 })),
      ...past.map((r, i) => ({ name: formatMonth(r.day), color: COLORS[i % COLORS.length], values: r.values })),
      ...(this.average().length ? [{ name: 'Durchschnitt der früheren', color: 'var(--mat-sys-outline)', values: this.average(), width: 4 }] : []),
    ];
  });
  /** Heutiger Tag im laufenden Verlauf. */
  protected readonly now = computed(() => {
    const running = this.roi().filter((r) => r.running).at(-1);
    return running ? running.values.length - 1 : null;
  });
  protected readonly events = computed(() => (this.now() === null ? [] : [{ index: this.now()!, label: 'heute' }]));
  protected readonly reading = computed(() => {
    const [running, now] = [this.roi().filter((r) => r.running).at(-1), this.now()];
    if (!running || now === null) return this.average().length ? `${this.lengths.find((l) => l.days === this.length())!.name} nach ${WORD[this.kind()]} stand Bitcoin im Schnitt beim ${this.times(this.average().at(-1)!)}en.` : '';
    const base = `Tag ${formatNumber(now)} nach ${WORD[this.kind()]} am ${formatDay(running.day)}: Bitcoin steht beim ${this.times(running.values[now]!)}en`;
    const past = this.roi().filter((r) => !r.running).map((r) => `${r.day.slice(0, 4)} beim ${this.times(r.values[now]!)}en`);
    return past.length ? `${base}, am selben Tag ${past.join(', ')}.` : `${base}.`;
  });
}
