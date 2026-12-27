import { Component, computed, input } from '@angular/core';

const [WIDTH, HEIGHT, PAD] = [120, 36, 3];

/** Kleiner Verlauf ohne Achsen; die Zahlen dazu stehen daneben. */
@Component({ selector: 'ks-sparkline', templateUrl: './sparkline.html', styleUrl: './sparkline.scss' })
export class Sparkline {
  readonly values = input.required<readonly number[]>();
  readonly label = input('');

  protected readonly points = computed(() => {
    const v = this.values();
    const [min, max] = [Math.min(...v), Math.max(...v)];
    return v.map((x, i) => [(i / Math.max(1, v.length - 1)) * (WIDTH - 2 * PAD) + PAD, HEIGHT - PAD - ((x - min) / (max - min || 1)) * (HEIGHT - 2 * PAD)]);
  });
  protected readonly path = computed(() => this.points().map(([x, y]) => `${x.toFixed(1)},${y.toFixed(1)}`).join(' '));
  protected readonly end = computed(() => this.points().at(-1));
}
