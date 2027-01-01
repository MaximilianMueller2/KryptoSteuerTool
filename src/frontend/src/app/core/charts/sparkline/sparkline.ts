import { Component, computed, input } from '@angular/core';

const [WIDTH, HEIGHT, PAD] = [120, 36, 3];

const textOf = (points: number[][]): string => points.map(([x, y]) => `${x.toFixed(1)},${y.toFixed(1)}`).join(' ');

/** Kleiner Verlauf ohne Achsen; die Zahlen dazu stehen daneben. */
@Component({ selector: 'ks-sparkline', templateUrl: './sparkline.html', styleUrl: './sparkline.scss' })
export class Sparkline {
  readonly values = input.required<readonly number[]>();
  /** Zum Vergleich gestrichelt dahinter, im selben Maßstab; gleich viele Werte wie `values`. */
  readonly base = input<readonly number[] | null>(null);
  readonly label = input('');

  private readonly bounds = computed(() => [this.values(), this.base() ?? []].flat().reduce(([min, max], v) => [Math.min(min, v), Math.max(max, v)], [Infinity, -Infinity]));
  protected readonly points = computed(() => this.place(this.values()));
  protected readonly path = computed(() => textOf(this.points()));
  protected readonly basePath = computed(() => (this.base() ? textOf(this.place(this.base()!)) : null));
  protected readonly end = computed(() => this.points().at(-1));

  private place(v: readonly number[]): number[][] {
    const [min, max] = this.bounds();
    return v.map((x, i) => [(i / Math.max(1, v.length - 1)) * (WIDTH - 2 * PAD) + PAD, HEIGHT - PAD - ((x - min) / (max - min || 1)) * (HEIGHT - 2 * PAD)]);
  }
}
