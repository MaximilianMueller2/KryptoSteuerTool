import { Component, computed, input, output } from '@angular/core';
import { linearTicks } from '../scales';

export interface GroupSeries { name: string; color: string }
/** `bars`: nebeneinander, je mit der Nummer ihrer Reihe; Negatives hängt unter der Nulllinie. `open`: noch nicht abgeschlossen, deshalb gestreift. */
export interface BarGroup { key: string; label: string; /** Zweite Zeile, z. B. das Jahr. */ sub?: string; bars: { series: number; value: number }[]; text: string; open?: boolean }

/** Säulen nebeneinander, um je Monat zu vergleichen. Jede Gruppe ist ein Knopf; die Zahlen dazu zeigt die Seite. Der Vergleich steht nie nur in der Farbe: Die Reihenfolge ist in jeder Gruppe gleich. */
@Component({ selector: 'ks-group-bars', templateUrl: './group-bars.html', styleUrl: './group-bars.scss' })
export class GroupBars {
  readonly groups = input.required<BarGroup[]>();
  readonly series = input.required<GroupSeries[]>();
  readonly selected = input<string | null>(null);
  readonly format = input.required<(v: number) => string>();
  /** Gestrichelte Linie, etwa eine Vereinbarung. */
  readonly limit = input<number | null>(null);
  /** Vor dieser Gruppe steht ein Trennstrich, etwa zwischen gemessen und vorausgeschätzt. */
  readonly divide = input<string | null>(null);
  readonly picked = output<string>();

  private readonly range = computed(() => {
    const all = [0, this.limit() ?? 0, ...this.groups().flatMap((g) => g.bars.map((b) => b.value))];
    const [max, min] = [Math.max(...all), Math.min(...all)];
    return max > min ? { max, min } : { max: 1, min: 0 };
  });
  private readonly share = (v: number): number => (Math.abs(v) / (this.range().max - this.range().min)) * 100;
  protected readonly zero = computed(() => this.share(this.range().max));
  protected readonly topOf = (v: number): number => this.zero() - Math.sign(v) * this.share(v);
  protected readonly ticks = computed(() => linearTicks(this.range().min, this.range().max, 4).map((v) => ({ v, top: this.topOf(v) })));
  protected readonly used = computed(() => this.series().filter((_, i) => this.groups().some((g) => g.bars.some((b) => b.series === i))));
  protected readonly columns = computed(() => this.groups().map((g) => ({ ...g, short: g.label.slice(0, 1), bars: g.bars.map((b) => ({ series: b.series, color: this.series()[b.series].color, down: b.value < 0, height: this.share(b.value), top: b.value < 0 ? this.zero() : this.topOf(b.value) })) })));
}
