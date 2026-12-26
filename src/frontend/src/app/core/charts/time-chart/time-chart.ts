import { AfterViewInit, Component, DestroyRef, ElementRef, computed, inject, input, model, signal, viewChild } from '@angular/core';
import { ChartNavigator } from '../chart-navigator/chart-navigator';
import { addDays, dateTicks, formatDay, formatNumber, formatUsd, linearTicks, logTicks, thin } from '../scales';
import { Span, clampSpan, moveSpan, presetSpan, zoomSpan } from '../span';
import { SpanPicker } from '../span-picker/span-picker';

type Values = readonly (number | null | undefined)[];

export interface ChartLine { name: string; color: string; values: Values; width?: number; step?: boolean }
export interface ChartArea { name: string; color: string; lower: Values; upper: Values }
/** Waagerechte Bezugslinie; der Name steht links, mit `end` rechts. */
export interface ChartGuide { name: string; value: number; end?: boolean }
export interface ChartMark { index: number; value: number; label: string; top: boolean }
/** Senkrechte Linie, z. B. ein Halving. */
export interface ChartEvent { index: number; label: string }

const PAD = { top: 18, right: 14, bottom: 26, left: 62 };
/** Erst ab dieser Länge lohnt sich eine Auswahl der Zeitspanne. */
const SPAN_FROM_DAYS = 30;
/** So weit muss die Maus gezogen werden, damit es als Auswahl gilt. */
const DRAG_PIXELS = 8;
/** Platzbedarf des Namens einer senkrechten Linie. */
const LABEL_PIXELS = 48;

/** Gewählte Zeitspanne: feste Länge bis heute oder eigener Ausschnitt. */
export type Choice = { days: number | null } | { span: Span };

/**
 * Linien und Flächen über Tage hinweg, mit Fadenkreuz, Tastaturbedienung und Tabelle. Linien lassen sich in der Legende ausblenden, die Zeitspanne über Knöpfe, eigene
 * Daten, die Leiste darunter, Ziehen im Schaubild, zwei Finger oder Strg und Mausrad wählen. Alle Werte einer Linie gehören zum selben Tagesindex;
 * mit `start` steht unten das Datum, ohne die Zahl der Tage.
 */
@Component({
  selector: 'ks-time-chart',
  imports: [ChartNavigator, SpanPicker],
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
  /** Erster und letzter Tag, der sich zeigen lässt; ohne `last` der letzte Wert der Linien. */
  readonly first = input(0);
  readonly last = input<number | null>(null);
  /** Anfangs gezeigte Zeitspanne in Tagen; `null` zeigt alles. */
  readonly days = input<number | null>(null);
  /** Gewählte Zeitspanne; zwei Schaubilder mit demselben Wert zeigen immer denselben Ausschnitt. */
  readonly choice = model<Choice | null>(null);
  /** Ohne eigene Auswahl der Zeitspanne, weil das Schaubild einem anderen folgt. */
  readonly follows = input(false);
  readonly log = input(false);
  readonly height = input(320);
  readonly format = input<(v: number) => string>(formatUsd);
  readonly axisFormat = input<((v: number) => string) | null>(null);
  /** Feste Grenzen der senkrechten Achse, z. B. 0 bis 100. */
  readonly domain = input<[number, number] | null>(null);
  /** Zusatz im Hinweisfeld, z. B. der Name des Rainbow-Bands. */
  readonly note = input<((index: number) => string | null) | null>(null);

  /** Tag, dessen Werte in der Legende stehen; ohne Angabe der letzte Wert jeder Linie. */
  readonly legendAt = input<number | null>(null);

  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private readonly destroyRef = inject(DestroyRef);
  protected readonly width = signal(720);
  protected readonly hover = signal<number | null>(null);
  protected readonly tableOpen = signal(false);
  protected readonly pad = PAD;

  private readonly hidden = signal<ReadonlySet<string>>(new Set());
  private readonly now = computed(() => Math.max(this.first() + 1, ...this.lines().map((l) => l.values.length - 1)));
  protected readonly bounds = computed<Span>(() => ({ from: this.first(), to: Math.max(this.first() + 1, this.last() ?? this.now()) }));
  protected readonly today = computed(() => Math.min(this.now(), this.bounds().to));
  /** Gezeigter Ausschnitt. Feste Zeiträume wandern mit neuen Daten mit, ein eigener Ausschnitt bleibt stehen. */
  protected readonly span = computed<Span>(() => {
    const choice = this.choice() ?? { days: this.days() };
    return 'span' in choice ? clampSpan(choice.span, this.bounds()) : presetSpan(choice.days, this.bounds(), this.today());
  });
  protected readonly preset = computed(() => {
    const choice = this.choice() ?? { days: this.days() };
    return 'span' in choice ? undefined : choice.days !== null && choice.days >= this.today() - this.bounds().from ? null : choice.days;
  });
  protected readonly long = computed(() => this.bounds().to - this.bounds().from > SPAN_FROM_DAYS);
  private readonly from = computed(() => this.span().from);
  private readonly to = computed(() => this.span().to);

  /** Alle Linien und benannten Flächen, die sich aus- und einblenden lassen. */
  protected readonly entries = computed(() => (this.lines().length > 1 ? [...this.lines(), ...this.areas()] : this.lines())
    .map((e) => ({ name: e.name, color: e.color, on: !this.hidden().has(e.name), value: 'values' in e ? this.lastValue(e.values) : '' })));
  protected readonly shownLines = computed(() => this.lines().filter((l) => !this.hidden().has(l.name)));
  private readonly shownAreas = computed(() => this.areas().filter((a) => !this.hidden().has(a.name)));
  /** Die Leiste zeigt die erste sichtbare Linie, die bis zum Ende reicht. */
  protected readonly main = computed(() => (this.shownLines().find((l) => l.values.length - 1 >= this.now()) ?? this.shownLines()[0])?.values ?? []);

  private readonly pointers = new Map<number, number>();
  private pinch: { distance: number; middle: number; span: Span } | null = null;
  private dragFrom: number | null = null;
  protected readonly selection = signal<{ x: number; width: number } | null>(null);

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
    this.shownLines().forEach((l) => take(l.values));
    this.shownAreas().forEach((a) => {
      take(a.lower);
      take(a.upper);
    });
    if (min > max) return this.log() ? [1, 10] : [0, 1];
    if (this.log()) {
      // Unter einem Tief steht sein Name; er braucht Platz über der Achse.
      const lows = this.marks().filter((m) => !m.top && this.shown(m.index)).map((m) => m.value / (max / min) ** 0.07);
      return [Math.min(min / 1.08, ...lows), max * 1.15];
    }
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
    this.shownLines().map((l) => ({ ...l, width: l.width ?? 2, path: this.linePath(l.values, !!l.step) })).reverse());

  protected readonly areaPaths = computed(() =>
    this.shownAreas().map((a) => {
      const upper = thin(a.upper, this.from(), this.to(), this.plotWidth()).filter((i) => a.lower[i] !== null && a.lower[i] !== undefined);
      const point = (values: Values) => (i: number) => `${this.x(i).toFixed(1)},${this.y(values[i]!).toFixed(1)}`;
      return { name: a.name, color: a.color, path: upper.length > 1 ? `M${upper.map(point(a.upper)).join('L')}L${[...upper].reverse().map(point(a.lower)).join('L')}Z` : '' };
    }));

  protected readonly guideLines = computed(() => {
    const [min, max] = this.yDomain();
    return this.guides().filter((g) => g.value >= min && g.value <= max).map((g) => ({ y: this.y(g.value), label: g.name, end: !!g.end }));
  });

  protected readonly markDots = computed(() =>
    this.marks().filter((m) => this.shown(m.index)).map((m) => {
      const x = this.x(m.index);
      const left = x > this.width() - 70;
      return { ...m, x, y: this.y(m.value), tx: left ? x - 8 : x < PAD.left + 40 ? x + 8 : x, anchor: left ? 'end' : x < PAD.left + 40 ? 'start' : 'middle' };
    }));

  /** Liegen zwei Linien dicht beieinander, stehen ihre Namen links und rechts davon statt übereinander. */
  protected readonly eventLines = computed(() => {
    const lines = this.events().filter((e) => this.shown(e.index)).map((e) => ({ x: this.x(e.index), label: e.label })).sort((a, b) => a.x - b.x);
    const near = (a?: { x: number }, b?: { x: number }) => !!a && !!b && b.x - a.x < LABEL_PIXELS;
    return lines.map((l, i) => ({ ...l, anchor: near(l, lines[i + 1]) ? 'end' : near(lines[i - 1], l) ? 'start' : 'middle' }));
  });

  protected readonly tip = computed(() => {
    const index = this.hover();
    if (index === null || !this.shown(index)) return null;
    const rows = this.shownLines().flatMap((l) => {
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
      const values = this.shownLines().map((l) => l.values[i]);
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

  protected toggle(name: string): void {
    const hidden = new Set(this.hidden());
    if (!hidden.delete(name)) hidden.add(name);
    // Eine Linie bleibt immer stehen, sonst wäre das Schaubild leer.
    if (this.lines().some((l) => !hidden.has(l.name))) this.hidden.set(hidden);
  }

  protected pickPreset(days: number | null): void {
    this.choice.set({ days });
  }

  protected pickSpan(span: Span): void {
    this.choice.set({ span: clampSpan(span, this.bounds()) });
  }

  protected down(event: PointerEvent): void {
    this.pointers.set(event.pointerId, event.clientX);
    if (this.pointers.size === 2) {
      const [a, b] = this.pointers.values();
      this.pinch = { distance: Math.max(20, Math.abs(a - b)), middle: this.dayAt((a + b) / 2), span: this.span() };
      this.dragFrom = null;
      this.hover.set(null);
      return;
    }
    if (event.pointerType === 'mouse' && event.button === 0 && this.long()) {
      this.dragFrom = event.clientX;
      (event.currentTarget as Element).setPointerCapture?.(event.pointerId);
    }
    this.hover.set(Math.round(this.dayAt(event.clientX)));
  }

  protected move(event: PointerEvent): void {
    if (this.pointers.has(event.pointerId)) this.pointers.set(event.pointerId, event.clientX);
    if (this.pinch && this.pointers.size === 2) {
      const [a, b] = this.pointers.values();
      this.pickSpan(zoomSpan(this.pinch.span, this.bounds(), this.pinch.distance / Math.max(20, Math.abs(a - b)), this.pinch.middle));
      return;
    }
    this.hover.set(Math.round(this.dayAt(event.clientX)));
    if (this.dragFrom === null) return;
    const [a, b] = [this.dragFrom, event.clientX].map((x) => this.x(this.dayAt(x))).sort((l, r) => l - r);
    this.selection.set(b - a >= DRAG_PIXELS ? { x: a, width: b - a } : null);
  }

  protected up(event: PointerEvent): void {
    if (this.dragFrom !== null && this.selection()) this.pickSpan({ from: this.dayAt(this.dragFrom), to: this.dayAt(event.clientX) });
    this.release(event);
  }

  protected release(event: PointerEvent): void {
    this.pointers.delete(event.pointerId);
    if (this.pointers.size < 2) this.pinch = null;
    this.dragFrom = null;
    this.selection.set(null);
  }

  protected leave(event: PointerEvent): void {
    if (this.dragFrom !== null) return;
    this.release(event);
    this.hover.set(null);
  }

  /** Nur mit gedrückter Strg-Taste (oder ⌘); sonst scrollt das Mausrad weiter die Seite. */
  protected wheel(event: WheelEvent): void {
    if (!(event.ctrlKey || event.metaKey) || !this.long()) return;
    event.preventDefault();
    this.pickSpan(zoomSpan(this.span(), this.bounds(), event.deltaY > 0 ? 1.25 : 0.8, this.dayAt(event.clientX)));
  }

  protected reset(): void {
    this.choice.set(null);
  }

  protected key(event: KeyboardEvent): void {
    const width = this.to() - this.from();
    const step = Math.max(1, Math.round(width / 100));
    const direction = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
    if (direction && event.shiftKey) this.pickSpan(moveSpan(this.span(), this.bounds(), direction * width * 0.2));
    else if (direction) this.hover.update((h) => Math.min(this.to(), Math.max(this.from(), (h ?? this.to()) + direction * step)));
    else if (event.key === '+' || event.key === '-') this.pickSpan(zoomSpan(this.span(), this.bounds(), event.key === '+' ? 0.7 : 1.4, this.hover() ?? this.to()));
    else if (event.key === '0') this.reset();
    else if (event.key === 'Escape') this.hover.set(null);
    else return;
    event.preventDefault();
  }

  private dayAt(clientX: number): number {
    const left = this.box().nativeElement.getBoundingClientRect().left;
    return this.from() + Math.min(1, Math.max(0, (clientX - left - PAD.left) / this.plotWidth())) * (this.to() - this.from());
  }

  private lastValue(values: Values): string {
    let i = Math.min(this.legendAt() ?? this.to(), values.length - 1);
    while (i > 0 && (values[i] === null || values[i] === undefined)) i--;
    const last = values[i];
    return last === null || last === undefined ? '' : this.format()(last);
  }

  private shown(index: number): boolean {
    return index >= this.from() && index <= this.to();
  }

  protected readonly dayLabel = (index: number): string => {
    const start = this.start();
    return start ? formatDay(addDays(start, index)) : `Tag ${formatNumber(index)}`;
  };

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
