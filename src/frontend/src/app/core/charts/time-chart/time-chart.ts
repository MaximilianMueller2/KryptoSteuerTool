import { AfterViewInit, Component, DestroyRef, ElementRef, computed, effect, inject, input, model, output, signal, untracked, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ChartStyle, PriceStyles } from '../chart-style/chart-style';
import { ChartNavigator } from '../chart-navigator/chart-navigator';
import { LevelLine, levelTag } from '../level-line/level-line';
import { TimeAxisView, axisHeight } from '../time-axis/time-axis';
import { timeAxis } from '../time-axis/time-scale';
import { DAY_MS, addDays, dayNumber, daysBetween, formatDay, formatNumber, formatUsd, linearTicks, logTicks, thin, valueAtPixel } from '../scales';
import { Bar, candleSize, candlesOf, sizeName } from '../price-candles';
import { PriceRanges } from '../price-ranges';
import { Span, clampSpan, presetSpan } from '../span';
import { SpanGestures } from '../span-gestures';
import { SpanPicker } from '../span-picker/span-picker';
import { zoomOf } from '../../screen-zoom';

type Values = readonly (number | null | undefined)[];

export interface ChartLine { name: string; color: string; values: Values; width?: number; step?: boolean }
export interface ChartArea { name: string; color: string; lower: Values; upper: Values }
/** Waagerechte Bezugslinie; der Name steht links, mit `end` rechts. Mit `fit` richtet sich die Achse auch nach ihr. */
export interface ChartGuide { name: string; value: number; end?: boolean; fit?: boolean; /** Nur zur Einordnung, zurückhaltend gezeichnet. */ soft?: boolean }
/** Pfeil in die Zukunft von einem Kurs zum nächsten; `dashed` für weniger wahrscheinliche. */
export interface ChartArrow { key: string; from: ChartPoint; to: ChartPoint; color: string; dashed?: boolean; /** Schwünge dazwischen. */ via?: ChartPoint[] }
export interface ChartPoint { index: number; value: number }
export interface ChartMark { index: number; value: number; label: string; top: boolean }
/** Senkrechte Linie, z. B. ein Halving. */
export interface ChartEvent { index: number; label: string }

/** Farbig hinterlegter Zeitraum. */
export interface ChartBand { name: string; color: string; from: number; to: number }

/** Kerzen statt der ersten Linie; jede umfasst `every` Tage, die erste beginnt mit Tag 0. */
export interface ChartCandles { every: number; open: number[]; high: number[]; low: number[]; close: number[] }
/** Kursbereich in einem Zeitraum. `soft`: nur zur Einordnung, zurückhaltend gezeichnet, der Name steht oben, mit `below` unten. */
export interface ChartBox { key: string; label: string; color: string; from: number; to: number; low: number; high: number; soft?: boolean; below?: boolean; /** Steht fett vor dem Namen, beides außerhalb des Kastens: darüber, mit `below` darunter. */ title?: string }

const PAD = { top: 18, right: 14, bottom: 26, left: 62 };
const CHAR_WIDTH = 6.2;

/** Reicht der Platz auch so nicht, verliert ein mehrfach vorkommender Name seine Beschriftung, die Linie bleibt: lieber ohne Namen als zwei Namen übereinander. */
export function withoutClash<T extends { x: number; label: string; anchor: string }>(lines: T[]): T[] {
  const left = (l: T) => l.x - l.label.length * CHAR_WIDTH * (l.anchor === 'end' ? 1 : l.anchor === 'middle' ? 0.5 : 0);
  const result: T[] = [];
  for (const line of lines) {
    const before = result.filter((l) => l.label !== '').at(-1);
    const clash = !!before && left(before) + before.label.length * CHAR_WIDTH > left(line) - 2;
    const often = (label: string) => lines.filter((l) => l.label === label).length > 1;
    if (clash && often(before.label)) result[result.indexOf(before)] = { ...before, label: '' };
    result.push(clash && !often(before.label) && often(line.label) ? { ...line, label: '' } : line);
  }
  return result;
}
/** Erst ab dieser Länge lohnt sich eine Auswahl der Zeitspanne. */
const SPAN_FROM_DAYS = 30;
/** Platzbedarf des Namens einer senkrechten Linie. */
const LABEL_PIXELS = 48;
/** Schmalere Kerzen werden zu einer zusammengefasst. */
const MIN_CANDLE = 4;

let clips = 0;

/** Gewählte Zeitspanne: feste Länge bis heute oder eigener Ausschnitt. */
export type Choice = { days: number | null } | { span: Span };

/**
 * Linien und Flächen über Tage hinweg, mit Fadenkreuz, Tastaturbedienung und Tabelle. Linien lassen sich in der Legende ausblenden, die Zeitspanne über Knöpfe, eigene
 * Daten, die Leiste darunter, Ziehen im Schaubild, zwei Finger oder Strg und Mausrad wählen. Alle Werte einer Linie gehören zum selben Tagesindex;
 * mit `start` steht unten das Datum, ohne die Zahl der Tage.
 */
@Component({
  selector: 'ks-time-chart',
  imports: [ChartNavigator, ChartStyle, LevelLine, MatButtonModule, MatIconModule, SpanPicker, TimeAxisView],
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
  readonly bands = input<ChartBand[]>([]);
  /** Fertige Kerzen; ohne eigene Wahl zeigt das Schaubild sie statt der Linie. */
  readonly candles = input<ChartCandles | null>(null);
  /** Nur bei Kursen: Name der Karte. Die erste Linie lässt sich dann auch als Kerzen zeigen, und die Wahl gilt nur für diese Karte. */
  readonly price = input<string | null>(null);
  /** Kürzel, zu dem es Hoch und Tief je Tag gibt. */
  readonly coin = input<string | null>(null);
  readonly boxes = input<ChartBox[]>([]);
  readonly arrows = input<ChartArrow[]>([]);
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
  /** Ohne die Knöpfe für feste Zeiträume, wenn das Schaubild eigene bekommt. */
  readonly presets = input(true);
  readonly log = input(false);
  readonly height = input(320);
  readonly format = input<(v: number) => string>(formatUsd);
  readonly axisFormat = input<((v: number) => string) | null>(null);
  /** So viel Prozent (0,1 = 10 %) des größten Werts zeigt die senkrechte Achse mindestens, damit kleine Schwankungen klein aussehen. */
  readonly spread = input(0);
  /** Feste Grenzen der senkrechten Achse, z. B. 0 bis 100. */
  readonly domain = input<[number, number] | null>(null);
  /** Zusatz im Hinweisfeld, z. B. der Name des Rainbow-Bands. */
  readonly note = input<((index: number) => string | null) | null>(null);

  /** Gezeigter Ausschnitt, auch der erste. */
  readonly shownSpan = output<Span>();

  /** Tag, dessen Werte in der Legende stehen; ohne Angabe der letzte Wert jeder Linie. */
  readonly legendAt = input<number | null>(null);

  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private readonly destroyRef = inject(DestroyRef);
  protected readonly width = signal(720);
  protected readonly tableOpen = signal(false);
  /** Lange Beschriftungen, etwa bei winzigen Kursen, bekommen links mehr Platz. */
  protected readonly pad = computed(() => ({ ...PAD, left: Math.max(PAD.left, 10 + 1.08 * CHAR_WIDTH * Math.max(0, ...this.yLabels().map((t) => t.label.length))) }));

  private readonly styles = inject(PriceStyles);
  private readonly priceRanges = inject(PriceRanges);
  /** Kerzen statt der ersten Linie. */
  protected readonly asCandles = computed(() => {
    const [card, usual] = [this.price(), this.candles() ? 'candles' as const : 'line' as const];
    return (card ? this.styles.of(card, usual) : usual) === 'candles';
  });
  /** Kürzel, dessen Hoch und Tief je Tag gerade gebraucht werden. */
  private readonly ranged = computed(() => (this.asCandles() && !this.candles() ? this.coin() : null));
  private readonly range = computed(() => { const coin = this.ranged(); return coin ? this.priceRanges.of(coin)() : null; });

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

  protected readonly gestures = new SpanGestures({
    span: () => this.span(), bounds: () => this.bounds(), enabled: () => this.long(), indexAt: (x) => this.dayAt(x), x: (i) => this.x(i), pick: (s) => this.pickSpan(s), reset: () => this.choice.set(null),
  });

  private readonly plotWidth = computed(() => Math.max(50, this.width() - this.pad().left - this.pad().right));
  protected readonly bottom = computed(() => this.height() - (this.timeAxis() ? axisHeight(this.timeAxis()!) : this.pad().bottom));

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
    for (const b of this.bars()) [min, max] = [Math.min(min, b.low), Math.max(max, b.high)];
    for (const b of this.boxes()) if (b.to > this.from() && b.from < this.to()) [min, max] = [Math.min(min, b.low), Math.max(max, b.high)];
    for (const v of [...this.guides().filter((g) => g.fit).map((g) => g.value), ...this.shownArrows().flatMap((a) => [...(a.via ?? []), a.to]).map((p) => p.value)]) [min, max] = [Math.min(min, v), Math.max(max, v)];
    if (min > max) return this.log() ? [1, 10] : [0, 1];
    if (this.log()) {
      // Unter einem Tief steht sein Name; er braucht Platz über der Achse.
      const room = (max / min) ** 0.07;
      const lows = [...this.marks().filter((m) => !m.top && this.shown(m.index)).map((m) => m.value), ...this.titled(true).map((b) => b.low)].map((v) => v / room);
      return [Math.min(min / 1.08, ...lows), Math.max(max * 1.15, ...this.titled(false).map((b) => b.high * room))];
    }
    const lack = Math.max(Math.abs(min), Math.abs(max)) * this.spread() - (max - min);
    if (lack > 0) [min, max] = [min - lack / 2, max + lack / 2];
    const room = (max - min || Math.abs(max) || 1) * 0.06;
    return [min >= 0 ? Math.max(0, min - room) : min - room, max + room];
  });

  private readonly titled = (below: boolean): ChartBox[] => this.boxes().filter((b) => b.title && !!b.below === below && b.to > this.from() && b.from < this.to());

  protected x(index: number): number {
    return this.pad().left + ((index - this.from()) / Math.max(1, this.to() - this.from())) * this.plotWidth();
  }

  protected y(value: number): number {
    const [min, max] = this.yDomain();
    const t = this.log() ? Math.log(value / min) / Math.log(max / min) : (value - min) / (max - min);
    return this.bottom() - t * (this.bottom() - this.pad().top);
  }

  private readonly yLabels = computed(() => {
    const [min, max] = this.yDomain();
    const format = this.axisFormat() ?? this.format();
    const values = this.log() ? logTicks(min, max) : linearTicks(min, max, 5);
    // Liegen die Werte dicht beieinander, wären gerundete Beschriftungen gleich.
    const exact = new Set(values.map(format)).size < values.length ? this.format() : format;
    return values.map((v) => ({ value: v, label: exact(v) }));
  });
  protected readonly yTicks = computed(() => this.yLabels().map((t) => ({ y: this.y(t.value), label: t.label })));

  /** Monate, Jahre oder Tage; `null` ohne Startdatum. */
  protected readonly timeAxis = computed(() => {
    const start = this.start();
    if (!start) return null;
    const day = dayNumber(start);
    return timeAxis((day + this.from()) * DAY_MS, (day + this.to()) * DAY_MS, this.plotWidth());
  });
  /** Ohne Startdatum zählt die Achse Tage. */
  protected readonly xTicks = computed(() => (this.start() ? [] : linearTicks(this.from(), this.to(), Math.max(2, Math.floor(this.plotWidth() / 90)))
    .map((v) => ({ x: this.x(v), label: formatNumber(v) })).filter((t) => t.x > this.pad().left + 14 && t.x < this.width() - this.pad().right - 14)));

  /** Die erste Linie ist die wichtigste und liegt deshalb oben. */
  protected readonly linePaths = computed(() =>
    this.shownLines().filter((l) => !this.asCandles() || l !== this.lines()[0]).map((l) => ({ ...l, width: l.width ?? 2, path: this.linePath(l.values, !!l.step) })).reverse());

  /** Steht eine Linie allein, füllt ein Verlauf die Fläche darunter; über eine Lücke hinweg nicht. */
  protected readonly fill = computed(() => {
    const [only, second] = this.shownLines();
    if (!only || second || this.lines().length > 1 || this.areas().length || this.bands().length || this.boxes().length || this.asCandles()) return null;
    const [path, days] = [this.linePath(only.values, !!only.step), thin(only.values, this.from(), this.to(), this.plotWidth())];
    return days.length > 1 && path.lastIndexOf('M') === 0 ? { color: only.color, path: `${path}V${this.bottom()}H${this.x(days[0]).toFixed(1)}Z` } : null;
  });
  /** Letzter Wert der wichtigsten Linie, damit man den heutigen Stand sofort sieht. */
  protected readonly end = computed(() => {
    const main = this.lines()[0];
    if (!main || this.asCandles() || this.hidden().has(main.name)) return null;
    let i = main.values.length - 1;
    while (i > 0 && (main.values[i] === null || main.values[i] === undefined)) i--;
    const value = main.values[i];
    return value === null || value === undefined || !this.shown(i) || (this.log() && value <= 0) ? null : { x: this.x(i), y: this.y(value), color: main.color };
  });

  protected readonly areaPaths = computed(() =>
    this.shownAreas().map((a) => {
      const upper = thin(a.upper, this.from(), this.to(), this.plotWidth()).filter((i) => a.lower[i] !== null && a.lower[i] !== undefined);
      const point = (values: Values) => (i: number) => `${this.x(i).toFixed(1)},${this.y(values[i]!).toFixed(1)}`;
      return { name: a.name, color: a.color, path: upper.length > 1 ? `M${upper.map(point(a.upper)).join('L')}L${[...upper].reverse().map(point(a.lower)).join('L')}Z` : '' };
    }));

  /** Kerzen im Ausschnitt; bei Platzmangel fassen sie mehrere zusammen. Ausgeblendet mit der ersten Linie, für die sie stehen. */
  private readonly bars = computed<Bar[]>(() => {
    const c = this.candles();
    if (!this.asCandles() || this.hidden().has(this.lines()[0]?.name)) return [];
    if (!c) return candlesOf(this.lines()[0]?.values ?? [], this.span(), this.size(), this.start(), this.range()).filter((b) => !this.log() || b.low > 0);
    const first = Math.max(0, Math.floor(this.from() / c.every));
    const last = Math.min(c.close.length - 1, Math.floor(this.to() / c.every));
    // Die genaue Breite hängt über die Beschriftung der Achse von den Kerzen ab, deshalb zählt hier die ungefähre.
    const size = Math.max(1, Math.ceil((MIN_CANDLE * (this.to() - this.from())) / c.every / Math.max(50, this.width() - PAD.left - PAD.right)));
    const bars: Bar[] = [];
    // Feste Gruppen, damit Kerzen beim Verschieben nicht springen.
    for (let i = Math.floor(first / size) * size; i <= last; i += size) {
      if (i * c.every < this.from()) continue;
      const end = Math.min(i + size, c.close.length);
      bars.push({ from: i * c.every, to: (i + size) * c.every, open: c.open[i], high: Math.max(...c.high.slice(i, end)), low: Math.min(...c.low.slice(i, end)), close: c.close[end - 1] });
    }
    return bars;
  });
  /** Tage je Kerze. Die genaue Breite hängt über die Beschriftung der Achse von den Kerzen ab, deshalb zählt die ungefähre. */
  private readonly size = computed(() => candleSize(this.to() - this.from(), Math.max(50, this.width() - PAD.left - PAD.right), MIN_CANDLE + 1));
  /** Was eine Kerze zeigt und was ihr fehlt. */
  protected readonly candleNote = computed(() => {
    const first = this.bars()[0];
    if (!first) return null;
    const known = !!this.candles() || !!this.range();
    return `Eine Kerze steht für ${sizeName(first.to - first.from)}. ${known ? 'Die Dochte zeigen den höchsten und tiefsten Kurs.' : 'Grundlage sind Schlusskurse; Ausschläge innerhalb eines Tages fehlen.'}`;
  });
  /** Je ein Pfad für steigende und fallende Kerzen. */
  protected readonly candlePaths = computed(() => {
    const paths = { up: '', down: '' };
    const f = (v: number) => v.toFixed(1);
    for (const b of this.bars()) {
      // Ein Tageswert steht auf seinem Tag, damit Linien und Kerzen übereinander liegen.
      const middle = b.to - b.from === 1 ? this.x(b.from) : this.x((b.from + b.to) / 2);
      const half = Math.max(0.8, ((this.x(b.to) - this.x(b.from)) / 2) * 0.65);
      const [top, low] = [this.y(Math.max(b.open, b.close)), this.y(Math.min(b.open, b.close))];
      paths[b.close >= b.open ? 'up' : 'down'] += `M${f(middle)},${f(this.y(b.high))}V${f(this.y(b.low))}M${f(middle - half)},${f(top)}H${f(middle + half)}V${f(Math.max(low, top + 1))}H${f(middle - half)}Z`;
    }
    return paths;
  });

  /** Kursbereiche; ihr Name steht darin, wenn er hineinpasst. */
  protected readonly boxRects = computed(() => this.boxes().filter((b) => b.to > this.from() && b.from < this.to()).map((b) => {
    const [x, end] = [this.x(Math.max(b.from, this.from())), this.x(Math.min(b.to, this.to()))];
    const [y, low] = [this.y(b.high), this.y(b.low)];
    const width = Math.max(3, end - x);
    const height = Math.max(3, low - y);
    return { ...b, x, y, width, height, tx: x + width / 2, ty: b.soft ? (b.below ? low - 6 : y + 14) : y + height / 2 + 4, fits: !b.title && height >= 15 && width >= b.label.length * CHAR_WIDTH + 6 };
  }));
  /** Überschriften der Bereiche, über oder unter dem Kasten, damit sie Pfeile nicht verdecken. */
  protected readonly boxTitles = computed(() => this.boxRects().flatMap((b) => {
    if (!b.title) return [];
    const half = (b.title.length * 9 + b.label.length * CHAR_WIDTH + 8) / 2;
    return [{ key: b.key, title: b.title, label: b.label, x: Math.max(this.pad().left + half, Math.min(this.width() - half - 2, b.tx)), y: b.below ? b.y + b.height + 18 : b.y - 8 }];
  }));

  private readonly shownArrows = computed(() => this.arrows().filter((a) => a.to.index > this.from() && a.from.index < this.to()));
  /** Schaft bis kurz vor die Spitze, damit ihr Ende genau auf dem Kurs liegt. */
  protected readonly arrowPaths = computed(() => this.shownArrows().map((a) => {
    const points = [a.from, ...(a.via ?? [])].map((p) => [this.x(p.index), this.y(p.value)]);
    const [[x1, y1], [x2, y2]] = [points[points.length - 1], [this.x(a.to.index), this.y(a.to.value)]];
    const length = Math.hypot(x2 - x1, y2 - y1) || 1;
    const [dx, dy] = [(x2 - x1) / length, (y2 - y1) / length];
    const [head, half] = a.dashed ? [9, 4.5] : [13, 6.5];
    const [bx, by] = [x2 - dx * head, y2 - dy * head];
    const f = (v: number) => v.toFixed(1);
    return {
      ...a, shaft: `M${[...points, [bx, by]].map(([x, y]) => `${f(x)},${f(y)}`).join('L')}`, head: `M${f(x2)},${f(y2)}L${f(bx - dy * half)},${f(by + dx * half)}L${f(bx + dy * half)},${f(by - dx * half)}Z`,
    };
  }));
  /** Beim Zoomen ragen Pfeile nicht über die Achsen hinaus. */
  protected readonly clip = `chart-clip-${++clips}`;

  protected readonly bandBoxes = computed(() => this.bands().filter((b) => b.to > this.from() && b.from < this.to()).map((b) => {
    const [x, end] = [this.x(Math.max(b.from, this.from())), this.x(Math.min(b.to, this.to()))];
    return { x, width: end - x, color: b.color };
  }));
  /** Jeder Name einmal, als Legende. */
  protected readonly bandNames = computed(() => [...new Map(this.bands().map((b) => [b.name, b.color]))].map(([name, color]) => ({ name, color })));

  protected readonly guideLines = computed(() => {
    const [min, max] = this.yDomain();
    return this.guides().filter((g) => g.value >= min && g.value <= max).map((g) => ({ y: this.y(g.value), label: g.name, end: !!g.end, soft: !!g.soft }));
  });

  protected readonly markDots = computed(() =>
    this.marks().filter((m) => this.shown(m.index)).map((m) => {
      const x = this.x(m.index);
      const left = x > this.width() - 70;
      return { ...m, x, y: this.y(m.value), tx: left ? x - 8 : x < this.pad().left + 40 ? x + 8 : x, anchor: left ? 'end' : x < this.pad().left + 40 ? 'start' : 'middle' };
    }));

  /** Liegen zwei Linien dicht beieinander, stehen ihre Namen links und rechts davon statt übereinander. */
  protected readonly eventLines = computed(() => {
    const lines = this.events().filter((e) => this.shown(e.index)).map((e) => ({ x: this.x(e.index), label: e.label })).sort((a, b) => a.x - b.x);
    const near = (a?: { x: number }, b?: { x: number }) => !!a && !!b && b.x - a.x < LABEL_PIXELS;
    const placed = lines.map((l, i) => ({ ...l, anchor: near(l, lines[i + 1]) ? 'end' : near(lines[i - 1], l) ? 'start' : 'middle' }));
    return withoutClash(placed);
  });

  protected readonly tip = computed(() => {
    const index = this.gestures.hover();
    if (index === null || !this.shown(index)) return null;
    const bar = this.bars().find((b) => index >= b.from && index < b.to);
    const rows = this.shownLines().filter((l) => !bar || l !== this.lines()[0]).flatMap((l) => {
      const v = l.values[index];
      return v === null || v === undefined ? [] : [{ name: l.name, color: l.color, value: this.format()(v), y: this.y(v) }];
    });
    const x = this.x(index);
    const candle = bar ? [['Open', bar.open], ['High', bar.high], ['Low', bar.low], ['Close', bar.close]].map(([name, v]) => ({ name: name as string, value: this.format()(v as number) })) : [];
    const title = bar && bar.to - bar.from > 1 ? `${this.dayLabel(Math.max(0, bar.from))} bis ${this.dayLabel(Math.min(bar.to - 1, this.today()))}` : this.dayLabel(index);
    return { x, rows, candle, title, note: this.note()?.(index) ?? null, flip: x > this.width() / 2 };
  });

  /** Betrag auf Höhe des Mauszeigers. */
  protected readonly level = computed(() => {
    const [index, y] = [this.gestures.hover(), this.gestures.height()];
    if (index === null || y === null || y < this.pad().top || y > this.bottom()) return null;
    const [min, max] = this.yDomain();
    const at = (py: number) => {
      const t = (this.bottom() - py) / (this.bottom() - this.pad().top);
      return this.log() ? min * (max / min) ** t : min + t * (max - min);
    };
    return { x: this.x(index), y, text: this.format()(valueAtPixel(at, y)), flip: this.x(index) > this.width() / 2 };
  });
  /** Das Hinweisfeld steht oben, außer am rechten Rand, wo es sonst das Schild mit dem Betrag verdeckt. */
  protected readonly tipBelow = computed(() => {
    const l = this.level();
    return !!l && l.y < this.height() / 2 && levelTag(l.x, l.text, l.flip, this.width()).tight;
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

  constructor() {
    effect(() => this.shownSpan.emit(this.span()));
    effect(() => { const coin = this.ranged(); if (coin) untracked(() => this.priceRanges.load(coin)); });
    // Beginnt die Reihe an einem anderen Tag, z. B. bei einem anderen Wert, zeigt ein eigener Ausschnitt weiter denselben Zeitraum.
    let before: { start: string | null; choice: Choice | null } | null = null;
    effect(() => {
      const now = { start: this.start(), choice: this.choice() };
      const last = before;
      before = now;
      if (!last?.start || !now.start || last.start === now.start || last.choice !== now.choice || !now.choice || !('span' in now.choice)) return;
      const [by, { from, to }, bounds] = [daysBetween(now.start, last.start), now.choice.span, untracked(this.bounds)];
      this.choice.set(to + by <= bounds.from || from + by >= bounds.to ? null : { span: { from: from + by, to: to + by } });
    });
  }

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

  private dayAt(clientX: number): number {
    const box = this.box().nativeElement;
    return this.from() + Math.min(1, Math.max(0, ((clientX - box.getBoundingClientRect().left) / zoomOf(box) - this.pad().left) / this.plotWidth())) * (this.to() - this.from());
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
