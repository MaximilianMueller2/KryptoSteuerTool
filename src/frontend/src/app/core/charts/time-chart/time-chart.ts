import { AfterViewInit, Component, DestroyRef, ElementRef, computed, inject, input, signal, viewChild } from '@angular/core';
import { addDays, dateTicks, formatDay, formatNumber, formatUsd, linearTicks, logTicks, thin } from '../scales';

type Values = readonly (number | null | undefined)[];

export interface ChartLine { name: string; color: string; values: Values; width?: number; step?: boolean }
export interface ChartArea { name: string; color: string; lower: Values; upper: Values }
/** Waagerechte Bezugslinie mit Namen. */
export interface ChartGuide { name: string; value: number }
export interface ChartMark { index: number; value: number; label: string; top: boolean }
/** Senkrechte Linie, z. B. ein Halving. */
export interface ChartEvent { index: number; label: string }

const PAD = { top: 18, right: 14, bottom: 26, left: 62 };

/**
 * Linien und Flächen über Tage hinweg, mit Fadenkreuz, Tastaturbedienung und Tabelle. Alle Werte einer Linie gehören zum selben Tagesindex;
 * mit `start` steht unten das Datum, ohne die Zahl der Tage.
 */
@Component({
  selector: 'ks-time-chart',
  templateUrl: './time-chart.html',
  styleUrl: './time-chart.scss',
})
export class TimeChart implements AfterViewInit {
  readonly label = input.required<string>();
  readonly lines = input.required<ChartLine[]>();
  readonly areas = input<ChartArea[]>([]);
  readonly guides = input<ChartGuide[]>([]);
  readonly marks = input<ChartMark[]>([]);
  readonly events = input<ChartEvent[]>([]);
  readonly start = input<string | null>(null);
  /** Erster und letzter gezeigter Tag. */
  readonly from = input(0);
  readonly to = input.required<number>();
  readonly log = input(false);
  readonly height = input(320);
  readonly format = input<(v: number) => string>(formatUsd);
  readonly axisFormat = input<((v: number) => string) | null>(null);
  /** Feste Grenzen der senkrechten Achse, z. B. 0 bis 100. */
  readonly domain = input<[number, number] | null>(null);
  /** Zusatz im Hinweisfeld, z. B. der Name des Rainbow-Bands. */
  readonly note = input<((index: number) => string | null) | null>(null);

  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private readonly destroyRef = inject(DestroyRef);
  protected readonly width = signal(720);
  protected readonly hover = signal<number | null>(null);
  protected readonly tableOpen = signal(false);
  protected readonly pad = PAD;

  private readonly plotWidth = computed(() => Math.max(50, this.width() - PAD.left - PAD.right));
  protected readonly bottom = computed(() => this.height() - PAD.bottom);

  private readonly yDomain = computed<[number, number]>(() => {
    const fixed = this.domain();
    if (fixed) return fixed;
    let min = Infinity;
    let max = -Infinity;
    const take = (values: Values) => {
      for (let i = this.from(); i <= this.to(); i++) {
        const v = values[i];
        if (v === null || v === undefined || (this.log() && v <= 0)) continue;
        if (v < min) min = v;
        if (v > max) max = v;
      }
    };
    this.lines().forEach((l) => take(l.values));
    this.areas().forEach((a) => {
      take(a.lower);
      take(a.upper);
    });
    if (min > max) return this.log() ? [1, 10] : [0, 1];
    if (this.log()) return [min / 1.08, max * 1.15];
    const room = (max - min || Math.abs(max) || 1) * 0.06;
    return [min >= 0 ? Math.max(0, min - room) : min - room, max + room];
  });

  protected x(index: number): number {
    return PAD.left + ((index - this.from()) / Math.max(1, this.to() - this.from())) * this.plotWidth();
  }

  protected y(value: number): number {
    const [min, max] = this.yDomain();
    const t = this.log() ? Math.log(value / min) / Math.log(max / min) : (value - min) / (max - min);
    return this.bottom() - t * (this.bottom() - PAD.top);
  }

  protected readonly yTicks = computed(() => {
    const [min, max] = this.yDomain();
    const format = this.axisFormat() ?? this.format();
    return (this.log() ? logTicks(min, max) : linearTicks(min, max, 5)).map((v) => ({ y: this.y(v), label: format(v) }));
  });

  protected readonly xTicks = computed(() => {
    const count = Math.max(2, Math.floor(this.plotWidth() / 90));
    const start = this.start();
    const ticks = start
      ? dateTicks(start, this.from(), this.to(), count)
      : linearTicks(this.from(), this.to(), count).map((v) => ({ index: v, label: formatNumber(v) }));
    return ticks.map((t) => ({ x: this.x(t.index), label: t.label })).filter((t) => t.x > PAD.left + 14 && t.x < this.width() - PAD.right - 14);
  });

  /** Die erste Linie ist die wichtigste und liegt deshalb oben. */
  protected readonly linePaths = computed(() =>
    this.lines().map((l) => ({ ...l, width: l.width ?? 2, path: this.linePath(l.values, !!l.step) })).reverse());

  protected readonly areaPaths = computed(() =>
    this.areas().map((a) => {
      const upper = thin(a.upper, this.from(), this.to(), this.plotWidth()).filter((i) => a.lower[i] !== null && a.lower[i] !== undefined);
      const point = (values: Values) => (i: number) => `${this.x(i).toFixed(1)},${this.y(values[i]!).toFixed(1)}`;
      return { name: a.name, color: a.color, path: upper.length > 1 ? `M${upper.map(point(a.upper)).join('L')}L${[...upper].reverse().map(point(a.lower)).join('L')}Z` : '' };
    }));

  protected readonly guideLines = computed(() => {
    const [min, max] = this.yDomain();
    return this.guides().filter((g) => g.value >= min && g.value <= max).map((g) => ({ y: this.y(g.value), label: g.name }));
  });

  protected readonly markDots = computed(() =>
    this.marks().filter((m) => this.shown(m.index)).map((m) => {
      const x = this.x(m.index);
      const left = x > this.width() - 70;
      return { ...m, x, y: this.y(m.value), tx: left ? x - 8 : x < PAD.left + 40 ? x + 8 : x, anchor: left ? 'end' : x < PAD.left + 40 ? 'start' : 'middle' };
    }));

  protected readonly eventLines = computed(() => this.events().filter((e) => this.shown(e.index)).map((e) => ({ x: this.x(e.index), label: e.label })));

  protected readonly legend = computed(() =>
    this.lines().map((l) => {
      let i = Math.min(this.to(), l.values.length - 1);
      while (i > 0 && (l.values[i] === null || l.values[i] === undefined)) i--;
      const last = l.values[i];
      return { name: l.name, color: l.color, value: last === null || last === undefined ? '' : this.format()(last) };
    }));

  protected readonly tip = computed(() => {
    const index = this.hover();
    if (index === null || !this.shown(index)) return null;
    const rows = this.lines().flatMap((l) => {
      const v = l.values[index];
      return v === null || v === undefined ? [] : [{ name: l.name, color: l.color, value: this.format()(v), y: this.y(v) }];
    });
    const x = this.x(index);
    return { x, rows, title: this.dayLabel(index), note: this.note()?.(index) ?? null, flip: x > this.width() / 2 };
  });

  /** Ein Wert je Monat (der letzte), neueste zuerst; ohne Datum etwa jeder dreißigste Tag. */
  protected readonly table = computed(() => {
    if (!this.tableOpen()) return [];
    const rows: { label: string; values: string[] }[] = [];
    const start = this.start();
    let month = '';
    for (let i = this.to(); i >= this.from() && rows.length < 120; i--) {
      const key = start ? addDays(start, i).slice(0, 7) : String(Math.floor(i / 30));
      if (key === month) continue;
      const values = this.lines().map((l) => l.values[i]);
      if (values.every((v) => v === null || v === undefined)) continue;
      month = key;
      rows.push({ label: this.dayLabel(i), values: values.map((v) => (v === null || v === undefined ? '–' : this.format()(v))) });
    }
    return rows;
  });

  ngAfterViewInit(): void {
    const box = this.box().nativeElement;
    if (typeof ResizeObserver === 'undefined') return;
    const observer = new ResizeObserver(([entry]) => {
      const width = Math.round(entry.contentRect.width);
      if (width > 0) this.width.set(width);
    });
    observer.observe(box);
    this.destroyRef.onDestroy(() => observer.disconnect());
  }

  protected point(event: PointerEvent): void {
    const left = this.box().nativeElement.getBoundingClientRect().left;
    const share = (event.clientX - left - PAD.left) / this.plotWidth();
    this.hover.set(Math.round(this.from() + Math.min(1, Math.max(0, share)) * (this.to() - this.from())));
  }

  protected key(event: KeyboardEvent): void {
    const step = Math.max(1, Math.round((this.to() - this.from()) / 100));
    const move = { ArrowLeft: -step, ArrowRight: step }[event.key];
    if (move) {
      event.preventDefault();
      this.hover.update((h) => Math.min(this.to(), Math.max(this.from(), (h ?? this.to()) + move)));
    } else if (event.key === 'Escape') this.hover.set(null);
  }

  private shown(index: number): boolean {
    return index >= this.from() && index <= this.to();
  }

  private dayLabel(index: number): string {
    const start = this.start();
    return start ? formatDay(addDays(start, index)) : `Tag ${formatNumber(index)}`;
  }

  private linePath(values: Values, step: boolean): string {
    let path = '';
    let before = -2;
    const size = Math.max(1, Math.ceil((this.to() - this.from() + 1) / Math.max(1, this.plotWidth() / 2)));
    for (const i of thin(values, this.from(), this.to(), this.plotWidth())) {
      const x = this.x(i).toFixed(1);
      const y = this.y(values[i]!).toFixed(1);
      // Größere Abstände sind Lücken in den Daten, sie werden nicht überbrückt.
      if (before < 0 || i - before > size * 2) path += `M${x},${y}`;
      else path += step ? `H${x}V${y}` : `L${x},${y}`;
      before = i;
    }
    return path;
  }
}
