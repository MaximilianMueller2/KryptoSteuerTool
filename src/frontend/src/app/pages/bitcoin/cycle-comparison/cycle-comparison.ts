import { Component, computed, input, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { daysBetween, formatDay, formatNumber } from '../../../core/charts/scales';
import { ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../chart-card/chart-card';
import { indexOf, lastIndex } from '../bitcoin-readings';

export type Anchor = 'low' | 'halving' | 'top';

/** Kräftig nur der laufende Zyklus; die drei davor behalten je Jahr ihre Farbe. */
const COLORS = ['var(--ks-price)', 'var(--ks-c1)', 'var(--ks-c2)', 'var(--ks-c3)'];

const TEXT: Record<Anchor, { word: string; help: string }> = {
  low: { word: 'Tief', help: 'Alle Zyklen starten am Tag ihres Tiefs bei 1. Die Höhe zeigt das Vielfache seitdem.' },
  halving: { word: 'Halving', help: 'Alle Zyklen starten am Tag des Halvings bei 1. Etwa alle vier Jahre halbiert sich die Zahl neu entstehender Bitcoin.' },
  top: { word: 'Hoch', help: 'Alle Zyklen starten am Tag ihres Hochs bei 1. Werte darunter zeigen, wie viel vom Hoch übrig war.' },
};

@Component({
  selector: 'ks-cycle-comparison',
  imports: [ChartCard, MatButtonToggleModule, TimeChart],
  templateUrl: './cycle-comparison.html',
  styleUrl: './cycle-comparison.scss',
})
export class CycleComparison {
  readonly view = input.required<BitcoinView>();
  protected readonly anchor = signal<Anchor>('low');

  protected readonly format = (v: number) => `${formatNumber(v, v < 10 ? 2 : 0)}-fach`;
  protected readonly axis = (v: number) => `${v.toLocaleString('de-DE', { maximumSignificantDigits: 2 })}-fach`;
  protected readonly text = computed(() => TEXT[this.anchor()]);
  protected readonly help = computed(() =>
    `${this.text().help} So lässt sich vergleichen, wo der laufende Zyklus im Verhältnis zu den früheren steht. Spätere Zyklen fielen bisher schwächer aus.`);

  /** Startpunkte der letzten vier Zyklen, neueste zuerst. */
  private readonly anchors = computed(() => {
    const v = this.view();
    const days = this.anchor() === 'halving'
      ? v.halvings.filter((d) => indexOf(v, d) >= 0 && indexOf(v, d) < lastIndex(v))
      : v.extremes.filter((e) => e.isTop === (this.anchor() === 'top')).map((e) => e.day);
    return days.slice(-COLORS.length).reverse();
  });

  protected readonly lines = computed<ChartLine[]>(() =>
    this.anchors().map((day, i) => {
      const { closes } = this.view();
      const from = indexOf(this.view(), day);
      const until = i === 0 ? closes.length : indexOf(this.view(), this.anchors()[i - 1]);
      return { name: `ab ${day.slice(0, 4)}`, color: COLORS[i], width: i === 0 ? 3 : 1.75, values: closes.slice(from, until).map((c) => c / closes[from]) };
    }));
  protected readonly to = computed(() => Math.max(1, ...this.lines().map((l) => l.values.length - 1)));
  protected readonly reading = computed(() => {
    const [day] = this.anchors();
    if (!day) return '';
    const v = this.view();
    const days = lastIndex(v) - indexOf(v, day);
    return `Heute ist Tag ${formatNumber(days)} seit dem ${this.text().word} am ${formatDay(day)}.`;
  });

  /** Abstände der bisherigen Zyklen. */
  protected readonly rows = computed(() => {
    const v = this.view();
    return v.extremes.flatMap((e, i) => {
      const halving = v.halvings.filter((h) => h < e.day).pop();
      if (!e.isTop || !halving) return [];
      const low = v.extremes[i + 1];
      return [{
        year: e.day.slice(0, 4), open: !e.confirmed || !low?.confirmed, toTop: daysBetween(halving, e.day), toLow: low ? daysBetween(e.day, low.day) : null,
        drop: low ? Math.round((1 - low.price / e.price) * 100) : null,
      }];
    });
  });
}
