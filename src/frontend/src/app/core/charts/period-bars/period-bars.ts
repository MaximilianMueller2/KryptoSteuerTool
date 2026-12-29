import { Component, computed, input, output } from '@angular/core';
import { linearTicks } from '../scales';

export interface BarSeries { name: string; color: string }
/** `values` je Reihe: Positives steht über der Nulllinie, Negatives darunter. */
export interface BarPeriod { key: string; label: string; /** Zweite Zeile, z. B. das Jahr. */ sub?: string; values: number[]; text: string }

/** Auf schmalen Bildschirmen: „Jan“ wird „J“, „2026“ wird „26“. */
const shortOf = (label: string): string => (/^\d{4}$/.test(label) ? label.slice(2) : label.slice(0, 1));

/** Gestapelte Säulen je Monat oder Jahr. Jede Säule ist ein Knopf; die Zahlen dazu zeigt die Seite. */
@Component({ selector: 'ks-period-bars', templateUrl: './period-bars.html', styleUrl: './period-bars.scss' })
export class PeriodBars {
  readonly periods = input.required<BarPeriod[]>();
  readonly series = input.required<BarSeries[]>();
  readonly selected = input<string | null>(null);
  readonly format = input.required<(v: number) => string>();
  /** Gestrichelte Linie, etwa eine Obergrenze; was sie bedeutet, schreibt die Seite dazu. */
  readonly limit = input<number | null>(null);
  readonly picked = output<string>();

  private readonly range = computed(() => {
    const sums = this.periods().map((p) => [p.values.reduce((s, v) => s + Math.max(0, v), 0), p.values.reduce((s, v) => s + Math.min(0, v), 0)]);
    const [max, min] = [Math.max(0, this.limit() ?? 0, ...sums.map((s) => s[0])), Math.min(0, ...sums.map((s) => s[1]))];
    return max - min > 0 ? { max, min } : { max: 1, min: 0 };
  });
  protected readonly share = (v: number): number => (Math.abs(v) / (this.range().max - this.range().min)) * 100;
  protected readonly zero = computed(() => this.share(this.range().max));
  protected readonly ticks = computed(() => linearTicks(this.range().min, this.range().max, 4).map((v) => ({ v, top: this.zero() - (v < 0 ? -1 : 1) * this.share(v) })));
  protected readonly limitTop = computed(() => (this.limit() === null ? null : this.zero() - this.share(this.limit()!)));
  protected readonly bars = computed(() => this.periods().map((p) => {
    const parts = p.values.map((v, i) => ({ height: this.share(v), color: this.series()[i].color, up: v > 0 })).filter((x) => x.height > 0);
    return { ...p, short: shortOf(p.label), up: parts.filter((x) => x.up), down: parts.filter((x) => !x.up) };
  }));
}
