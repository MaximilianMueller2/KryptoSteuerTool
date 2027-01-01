import { Component, computed, inject, input } from '@angular/core';
import { PriceStyles } from '../chart-style/chart-style';
import { candlesOf } from '../price-candles';

const [WIDTH, HEIGHT, PAD] = [120, 36, 3];

/** Ab so vielen Werten fasst eine Kerze zwei zusammen. */
const DENSE = 30;

const textOf = (points: number[][]): string => points.map(([x, y]) => `${x.toFixed(1)},${y.toFixed(1)}`).join(' ');

/** Kleiner Verlauf ohne Achsen; die Zahlen dazu stehen daneben. */
@Component({ selector: 'ks-sparkline', templateUrl: './sparkline.html', styleUrl: './sparkline.scss' })
export class Sparkline {
  readonly values = input.required<readonly number[]>();
  /** Zum Vergleich gestrichelt dahinter, im selben Maßstab; gleich viele Werte wie `values`. */
  readonly base = input<readonly number[] | null>(null);
  readonly label = input('');
  /** Nur bei Kursen: Name der Karte, deren Wahl zwischen Linie und Kerzen gilt. */
  readonly price = input<string | null>(null);
  private readonly styles = inject(PriceStyles);

  private readonly bounds = computed(() => [this.values(), this.base() ?? []].flat().reduce(([min, max], v) => [Math.min(min, v), Math.max(max, v)], [Infinity, -Infinity]));
  protected readonly points = computed(() => this.place(this.values()));
  protected readonly path = computed(() => textOf(this.points()));
  protected readonly basePath = computed(() => (this.base() ? textOf(this.place(this.base()!)) : null));
  protected readonly end = computed(() => this.points().at(-1));

  /** Kerzen aus den Werten der Reihe; bei vielen fasst eine zwei Werte zusammen. */
  protected readonly candles = computed(() => {
    const [v, card] = [this.values(), this.price()];
    if (!card || v.length < 2 || this.styles.of(card) !== 'candles') return null;
    const size = v.length > DENSE ? 2 : 1;
    const [min, max] = this.bounds();
    const step = (WIDTH - 2 * PAD) / v.length;
    const y = (x: number) => (HEIGHT - PAD - ((x - min) / (max - min || 1)) * (HEIGHT - 2 * PAD)).toFixed(1);
    const paths = { up: '', down: '' };
    for (const b of candlesOf(v, { from: 0, to: v.length - 1 }, size, null)) {
      const [x, half] = [PAD + ((b.from + b.to) / 2) * step, (step * size) / 3];
      paths[b.close >= b.open ? 'up' : 'down'] += `M${x.toFixed(1)},${y(b.high)}V${y(b.low)}M${(x - half).toFixed(1)},${y(b.open)}H${(x + half).toFixed(1)}V${y(b.close)}H${(x - half).toFixed(1)}Z`;
    }
    return paths;
  });

  private place(v: readonly number[]): number[][] {
    const [min, max] = this.bounds();
    return v.map((x, i) => [(i / Math.max(1, v.length - 1)) * (WIDTH - 2 * PAD) + PAD, HEIGHT - PAD - ((x - min) / (max - min || 1)) * (HEIGHT - 2 * PAD)]);
  }
}
