import { AfterViewInit, Component, DestroyRef, ElementRef, computed, inject, input, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { ChartPattern, ChartView, TurnZone } from '../../../core/api/chart-api';
import { ChartStyle, PriceStyles } from '../../../core/charts/chart-style/chart-style';
import { ChartNavigator } from '../../../core/charts/chart-navigator/chart-navigator';
import { LevelLine, levelTag } from '../../../core/charts/level-line/level-line';
import { formatNumber, linearTicks, priceIn, valueAtPixel } from '../../../core/charts/scales';
import { sessionAxis } from '../../../core/charts/time-axis/session-axis';
import { timeAxis } from '../../../core/charts/time-axis/time-scale';
import { TimeAxisView } from '../../../core/charts/time-axis/time-axis';
import { Span, clampSpan } from '../../../core/charts/span';
import { SpanGestures } from '../../../core/charts/span-gestures';
import { zoomOf } from '../../../core/screen-zoom';
import { PATTERNS, isOpen, patternKey } from '../chart-readings';
import { Theory } from '../chart-theories';

/** Was sich über den Kerzen einblenden lässt. */
export type Layer = 'structure' | 'patterns' | 'zones' | 'levels' | 'signals' | 'past';

const PAD = { top: 16, right: 74, bottom: 42, left: 8 };
const HEIGHT = 456;
/** Platz rechts vom letzten Kurs, in Kerzen, für Ziele und laufende Zonen. */
const AHEAD = 8;
/** So viel Platz brauchen die Pfeile der Theorien. */
const AHEAD_THEORIES = 36;
const SHOWN = 160;
/** Unter diesem Abstand werden mehrere Kerzen zu einer zusammengefasst. */
const MIN_STEP = 3;
const LINE = 13;
const LETTER = 6.6;

interface Label { x: number; y: number; text: string; anchor: 'start' | 'middle' | 'end'; strong?: boolean }

const seconds = { '1h': 3600, '4h': 14_400, '1d': 86_400, '1w': 604_800 } as const;
const hourly = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
const hourlyLong = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
const daily = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: '2-digit', timeZone: 'UTC' });

/** Kerzen mit Struktur, Mustern, Zonen und Signalen. Bedienung wie bei den übrigen Schaubildern. */
@Component({
  selector: 'ks-candle-chart',
  imports: [ChartNavigator, ChartStyle, LevelLine, MatButtonToggleModule, TimeAxisView],
  templateUrl: './candle-chart.html',
  styleUrl: './candle-chart.scss',
})
export class CandleChart implements AfterViewInit {
  readonly view = input.required<ChartView>();
  readonly label = input.required<string>();
  readonly layers = input.required<ReadonlySet<Layer>>();
  /** Hervorgehobenes Muster mit Ziel und Stopp; der Ausschnitt springt dorthin. */
  readonly selected = input<ChartPattern | null>(null);
  /** Mögliche Fortsetzungen als Pfeile; eine einzelne zusätzlich mit Ziel und Stopp. */
  readonly theories = input<Theory[]>([]);
  /** Nur das Schaubild, ohne Auswahl der Kerzenzahl und ohne Tabelle. */
  readonly compact = input(false);

  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private readonly destroyRef = inject(DestroyRef);
  private readonly styles = inject(PriceStyles);
  protected readonly asLine = computed(() => this.styles.of('patterns', 'candles') === 'line');
  protected readonly width = signal(720);
  protected readonly tableOpen = signal(false);
  protected readonly pad = PAD;
  protected readonly height = HEIGHT;
  protected readonly bottom = HEIGHT - PAD.bottom;
  protected readonly presets = [{ count: 80, name: '80' }, { count: SHOWN, name: '160' }, { count: 400, name: '400' }, { count: null, name: 'Alle' }];

  private readonly price = computed(() => priceIn(this.view().unit));
  private readonly last = computed(() => this.view().candles.close.length - 1);
  protected readonly closes = computed(() => this.view().candles.close);
  private readonly ahead = computed(() => (this.theories().length ? AHEAD_THEORIES : AHEAD));
  protected readonly bounds = computed<Span>(() => ({ from: 0, to: this.last() + this.ahead() }));
  /** Eigener Ausschnitt; ein Wechsel von Coin, Zeitebene oder Muster setzt ihn zurück, neue Kurse nicht. */
  private readonly choice = linkedSignal<string, { count: number | null } | { span: Span }>({
    source: computed(() => `${this.view().symbol}|${this.view().timeframe}|${this.key(this.selected())}`),
    // Was hier gelesen wird, soll nichts auslösen: Jeder Abruf bringt das gewählte Muster als neues Objekt.
    computation: () => untracked(() => {
      const p = this.selected();
      if (!p) return { count: SHOWN };
      const room = Math.max(20, Math.round((p.known - p.start) * 0.6));
      return { span: { from: p.start - room, to: p.exit === null ? this.last() + Math.max(room, AHEAD_THEORIES) : p.exit + room } };
    }),
  });
  protected readonly preset = computed(() => {
    const c = this.choice();
    return 'span' in c ? undefined : c.count;
  });
  protected readonly span = computed<Span>(() => {
    const [c, bounds] = [this.choice(), this.bounds()];
    return 'span' in c ? clampSpan(c.span, bounds) : c.count === null ? bounds : clampSpan({ from: bounds.to - c.count, to: bounds.to }, bounds);
  });

  private readonly plotWidth = computed(() => Math.max(50, this.width() - PAD.left - PAD.right));
  protected readonly gestures = new SpanGestures({
    span: () => this.span(), bounds: () => this.bounds(), enabled: () => true, indexAt: (x) => this.indexAt(x), x: (i) => this.x(i), pick: (s) => this.pick(s), reset: () => this.zoom(SHOWN),
  });

  protected zoom(count: number | null): void {
    this.choice.set({ count });
  }

  protected pick(span: Span): void {
    this.choice.set({ span: clampSpan(span, this.bounds()) });
  }

  /** Kerzen im Ausschnitt, bei Platzmangel zusammengefasst. */
  private readonly bars = computed(() => {
    const c = this.view().candles;
    const { from, to } = this.span();
    const size = Math.max(1, Math.ceil(((to - from + 1) * MIN_STEP) / this.plotWidth()));
    const bars: { at: number; open: number; high: number; low: number; close: number; volume: number }[] = [];
    for (let i = from; i <= Math.min(to, this.last()); i += size) {
      const end = Math.min(i + size - 1, to, this.last());
      const bar = { at: (i + end) / 2, open: c.open[i], high: c.high[i], low: c.low[i], close: c.close[end], volume: 0 };
      for (let j = i; j <= end; j++) {
        bar.high = Math.max(bar.high, c.high[j]);
        bar.low = Math.min(bar.low, c.low[j]);
        bar.volume += c.volume[j];
      }
      bars.push(bar);
    }
    return bars;
  });

  private readonly domain = computed<[number, number]>(() => {
    const min = Math.min(...this.bars().map((b) => b.low));
    const max = Math.max(...this.bars().map((b) => b.high));
    const range = max - min || max * 0.01;
    let [low, high] = [min, max];
    const room = this.theories().length > 1 ? 0.5 : 1;
    const p = this.selected();
    // Ziel und Stopp gehören ins Bild, solange die Kerzen dabei lesbar bleiben.
    for (const v of [p?.target, p?.stop, ...this.theories().flatMap((t) => [t.via, t.target, this.theories().length === 1 ? t.stop : null])]) {
      if (!v) continue;
      low = Math.min(low, Math.max(v, min - range * room));
      high = Math.max(high, Math.min(v, max + range * room));
    }
    return [low - range * 0.08, high + range * 0.08];
  });

  protected x(index: number): number {
    const { from, to } = this.span();
    return PAD.left + ((index - from) / Math.max(1, to - from)) * this.plotWidth();
  }

  protected y(price: number): number {
    const [min, max] = this.domain();
    return this.bottom - ((price - min) / (max - min)) * (this.bottom - PAD.top);
  }

  private readonly step = computed(() => this.plotWidth() / Math.max(1, this.bars().length + this.ahead()));

  /** Je ein Pfad für steigende und fallende Kerzen; steigende sind hohl, damit die Richtung nicht nur an der Farbe hängt. */
  protected readonly bodies = computed(() => {
    const half = Math.max(1, Math.min(9, this.step() * 0.35));
    const paths = { up: '', down: '' };
    for (const b of this.bars()) {
      const [x, open, close] = [this.x(b.at), this.y(b.open), this.y(b.close)];
      const [top, low] = [Math.min(open, close), Math.max(open, close, Math.min(open, close) + 1)];
      const f = (v: number) => v.toFixed(1);
      paths[b.close >= b.open ? 'up' : 'down'] += `M${f(x)},${f(this.y(b.high))}V${f(top)}M${f(x)},${f(low)}V${f(this.y(b.low))}M${f(x - half)},${f(top)}H${f(x + half)}V${f(low)}H${f(x - half)}Z`;
    }
    return { ...paths, hollow: half >= 2 };
  });

  /** Nur die Schlusskurse, für alle, die Linien lieber lesen; Muster und Zonen bleiben stehen. */
  protected readonly closeLine = computed(() => (this.asLine() ? this.bars().map((b, i) => `${i ? 'L' : 'M'}${this.x(b.at).toFixed(1)},${this.y(b.close).toFixed(1)}`).join('') : ''));

  protected readonly volume = computed(() => {
    const max = Math.max(...this.bars().map((b) => b.volume)) || 1;
    const half = Math.max(1, Math.min(9, this.step() * 0.35));
    return this.bars().map((b) => `M${(this.x(b.at) - half).toFixed(1)},${this.bottom}v${(-(b.volume / max) * 56).toFixed(1)}h${(2 * half).toFixed(1)}V${this.bottom}Z`).join('');
  });

  protected readonly yTicks = computed(() => linearTicks(...this.domain(), 6).map((v) => ({ y: this.y(v), label: this.axis(v) })));
  protected readonly timeAxis = computed(() => {
    const { from, to } = this.span();
    const local = seconds[this.view().timeframe] < 86_400;
    if (this.view().sessions) {
      const times = this.view().candles.time.slice(from, to + 1).map((t) => t * 1000);
      return sessionAxis(times, (i) => (i / Math.max(1, to - from)) * this.plotWidth(), this.plotWidth(), local);
    }
    return timeAxis(this.at(from), this.at(to), this.plotWidth(), local);
  });

  protected readonly now = computed(() => ({ y: this.y(this.view().price), label: this.axis(this.view().price), up: (this.bars().at(-1)?.close ?? 0) >= (this.bars().at(-1)?.open ?? 0) }));

  protected readonly levels = computed(() => {
    if (!this.layers().has('levels')) return [];
    return this.view().levels.map((l) => ({ y: this.y(l.price), label: `${l.isSupport ? 'Support' : 'Resistance'} · ${l.touches}×` })).filter((l) => l.y > PAD.top && l.y < this.bottom);
  });

  protected readonly zones = computed(() => {
    if (!this.layers().has('zones')) return [];
    const [end, last] = [this.span().to, this.last()];
    return this.view().zones.filter((z) => (z.broken === null || this.layers().has('past')) && this.zoneEnd(z, last) >= this.span().from && z.from <= end).map((z) => {
      const x = Math.max(PAD.left, this.x(z.from - 0.5));
      const right = Math.min(this.x(this.zoneEnd(z, last) + 0.5), this.width() - PAD.right);
      return { x, width: Math.max(4, right - x), y: this.y(z.high), height: Math.max(4, this.y(z.low) - this.y(z.high)), top: z.isTop, broken: z.broken !== null, label: z.isTop ? 'Top Zone' : 'Bottom Zone' };
    });
  });

  protected readonly structure = computed(() => {
    if (!this.layers().has('structure')) return null;
    const { from, to } = this.span();
    const all = this.view().swings;
    const points = all.filter((s, i) => (all[i + 1]?.index ?? s.index) >= from && (all[i - 1]?.index ?? s.index) <= to).map((s) => ({ ...s, x: this.x(s.index), y: this.y(s.price) }));
    // Namen erst, wenn zwischen den Wendepunkten genug Platz ist.
    const roomy = points.length < 2 || this.plotWidth() / points.length >= 24;
    return {
      path: points.map((p, i) => `${i ? 'L' : 'M'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(''),
      labels: roomy ? points.filter((p) => p.label && p.index >= from && p.index <= to).map((p) => ({ x: p.x, y: p.isTop ? p.y - 6 : p.y + 14, label: p.label! })) : [],
    };
  });

  protected readonly shapes = computed(() => {
    const chosen = this.selected();
    const { from, to } = this.span();
    const list = this.layers().has('patterns') ? this.view().patterns.filter((p) => isOpen(p) || this.layers().has('past')) : [];
    const key = this.key(chosen);
    return [...list.filter((p) => this.key(p) !== key), ...(chosen ? [chosen] : [])].filter((p) => p.start <= to && (p.exit ?? p.entry ?? p.known) >= from).map((p) => ({
      key: this.key(p), strong: p === chosen, name: PATTERNS[p.id].name,
      lines: p.outline.map((line) => line.map((o, i) => `${i ? 'L' : 'M'}${this.x(o.index).toFixed(1)},${this.y(o.price).toFixed(1)}`).join('')),
      points: p.outline.flat().map((o) => ({ x: this.x(o.index), y: this.y(o.price), label: o.label })),
      entry: p.entry !== null ? { x: this.x(p.entry), y: this.y(this.view().candles.close[p.entry]), up: p.up } : null,
    }));
  });

  /** Vom heutigen Kurs zum Ziel, bei wartenden Theorien über den Kurs, ab dem sie gelten. Liegt das Ziel außerhalb, endet der Pfeil am Rand. */
  protected readonly arrows = computed(() => {
    const last = this.last();
    const [ceiling, floor, right] = [PAD.top + 8, this.bottom - 8, this.width() - PAD.right];
    const list = this.theories().map((t, i) => ({ t, number: i + 1, goal: t.target ?? t.via })).filter((a) => a.goal !== null).map(({ t, number, goal }) => {
      const points = [[last, this.view().price], ...(t.via === null || t.target === null ? [] : [[last + AHEAD_THEORIES * 0.28, t.via]]), [last + AHEAD_THEORIES * 0.52, goal!]].map(([at, price]) => ({ x: this.x(at), y: this.y(price) }));
      const [from, to] = points.slice(-2);
      const y = Math.min(floor, Math.max(ceiling, to.y));
      if (y !== to.y && to.y !== from.y) {
        to.x = from.x + (to.x - from.x) * Math.max(0, (y - from.y) / (to.y - from.y));
        to.y = y;
      }
      const angle = (Math.atan2(to.y - from.y, to.x - from.x) * 180) / Math.PI;
      const label = `${number} · ${this.price()(goal!)}`;
      return {
        key: t.key, up: t.up, running: t.running, path: points.map((p, k) => `${k ? 'L' : 'M'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(''), head: `translate(${to.x.toFixed(1)} ${to.y.toFixed(1)}) rotate(${angle.toFixed(0)})`,
        // Auf schmalen Schirmen reicht die Nummer, der Kurs steht auf der Karte.
        x: to.x + 12, y: to.y + 4, label: to.x + 12 + label.length * LETTER <= right ? label : `${number}`,
      };
    });
    // Dicht beieinander liegende Ziele bekommen untereinander Platz.
    const sorted = [...list].sort((a, b) => a.y - b.y);
    for (let i = 1; i < sorted.length; i++) sorted[i].y = Math.max(sorted[i].y, sorted[i - 1].y + LINE + 1);
    return list;
  });

  /** Ziel und Stopp des gewählten Musters oder der einzelnen Theorie. */
  protected readonly plan = computed(() => {
    const [only, chosen] = [this.theories().length === 1 ? this.theories()[0] : null, this.selected()];
    const p = only ?? chosen;
    if (!p || p.up === null) return [];
    const x = Math.max(PAD.left, chosen ? this.x(chosen.entry ?? chosen.known) : this.x(this.last()));
    return [{ price: p.target, name: 'Ziel', good: true }, { price: p.stop, name: 'Stopp', good: false }].filter((l) => l.price !== null)
      .map((l) => ({ ...l, x, y: this.y(l.price!), label: `${l.name} ${this.price()(l.price!)}` })).filter((l) => l.y >= PAD.top - 4 && l.y <= this.bottom);
  });

  /** Alle Beschriftungen, wichtige zuerst; was eine frühere überdecken würde, fällt weg. */
  protected readonly labels = computed(() => {
    const right = this.width() - PAD.right;
    const shapes = [...this.shapes()].reverse();
    const all: Label[] = [
      ...(this.theories().length > 1 ? this.arrows() : []).map((a) => ({ x: a.x, y: a.y, text: a.label, anchor: 'start' as const, strong: true })),
      ...this.plan().map((p) => ({ x: right - 4, y: p.y - 5, text: p.label, anchor: 'end' as const, strong: true })),
      ...shapes.filter((s) => s.strong).flatMap((s) => s.points.filter((p) => p.label).map((p) => ({ x: p.x, y: p.y - 8, text: p.label!, anchor: 'middle' as const, strong: true }))),
      ...shapes.map((s) => {
        const seen = s.points.filter((p) => p.x >= PAD.left && p.x <= right);
        const peak = (seen.length ? seen : s.points).reduce((a, b) => (b.y < a.y ? b : a));
        return { x: peak.x, y: Math.max(12, peak.y - 20), text: s.name, anchor: 'middle' as const, strong: true };
      }),
      ...this.zones().map((z) => ({ x: z.x + 2, y: Math.max(12, z.y - 5), text: z.label, anchor: 'start' as const })),
      ...this.levels().map((l) => ({ x: PAD.left + 4, y: l.y - 4, text: l.label, anchor: 'start' as const })),
      ...(this.structure()?.labels ?? []).map((l) => ({ x: l.x, y: l.y, text: l.label, anchor: 'middle' as const })),
    ];
    const taken: { left: number; right: number; y: number }[] = [];
    return all.filter((l) => {
      const width = l.text.length * LETTER;
      if (l.strong && l.anchor === 'middle') l.x = Math.min(right - width / 2, Math.max(PAD.left + width / 2, l.x));
      const left = l.x - { start: 0, middle: width / 2, end: width }[l.anchor];
      if (left + width < PAD.left || left > right || taken.some((t) => left < t.right && left + width > t.left && Math.abs(t.y - l.y) < LINE)) return false;
      taken.push({ left, right: left + width, y: l.y });
      return true;
    });
  });

  protected readonly signals = computed(() => {
    if (!this.layers().has('signals')) return [];
    const { from, to } = this.span();
    const c = this.view().candles;
    return this.view().signals.filter((s) => s.up !== null && s.at >= from && s.at <= to).map((s) => {
      const [x, y] = [this.x(s.at), s.up ? this.y(c.low[s.at]) + 8 : this.y(c.high[s.at]) - 8];
      return { up: s.up, path: `M${x.toFixed(1)},${y.toFixed(1)}l4,${s.up ? 7 : -7}h-8Z` };
    });
  });

  protected readonly tip = computed(() => {
    const index = this.gestures.hover();
    const c = this.view().candles;
    if (index === null || index < this.span().from || index > Math.min(this.span().to, this.last())) return null;
    const x = this.x(index);
    const change = (c.close[index] / c.open[index] - 1) * 100;
    const notes = [
      ...this.view().signals.filter((s) => index >= s.first && index <= s.at).map((s) => PATTERNS[s.id].name),
      ...this.view().swings.filter((s) => s.index === index && s.label).map((s) => ({ HH: 'Higher High', HL: 'Higher Low', LH: 'Lower High', LL: 'Lower Low' })[s.label!]),
      ...this.view().zones.filter((z) => index >= z.from && index <= z.to).map((z) => (z.isTop ? 'Top Zone' : 'Bottom Zone')),
    ];
    return {
      x, flip: x > this.width() / 2, title: this.time(index, true) + (index === this.last() && this.view().running ? ' (läuft noch)' : ''), notes: [...new Set(notes)],
      rows: [['Open', c.open[index]], ['High', c.high[index]], ['Low', c.low[index]], ['Close', c.close[index]]].map(([name, v]) => ({ name: name as string, value: this.price()(v as number) })),
      change: `${change >= 0 ? '+' : '−'}${formatNumber(Math.abs(change), 2)} %`,
    };
  });

  /** Betrag auf Höhe des Mauszeigers, auch rechts vom letzten Kurs. */
  protected readonly level = computed(() => {
    const [index, y] = [this.gestures.hover(), this.gestures.height()];
    if (index === null || y === null || y < PAD.top || y > this.bottom) return null;
    const [min, max] = this.domain();
    const at = (py: number) => min + ((this.bottom - py) / (this.bottom - PAD.top)) * (max - min);
    return { x: this.x(index), y, text: this.price()(valueAtPixel(at, y)), flip: this.x(index) > this.width() / 2 };
  });
  /** Das Hinweisfeld steht oben, außer wo es sonst das Schild mit dem Betrag verdeckt. */
  protected readonly tipBelow = computed(() => {
    const l = this.level();
    return !!l && l.y < HEIGHT / 2 && levelTag(l.x, l.text, l.flip, this.width()).tight;
  });

  protected readonly table = computed(() => {
    if (!this.tableOpen()) return [];
    const c = this.view().candles;
    const to = Math.min(this.span().to, this.last());
    return Array.from({ length: Math.min(100, to - this.span().from + 1) }, (_, i) => to - i).map((i) => ({ time: this.time(i, true), values: [c.open[i], c.high[i], c.low[i], c.close[i]].map(this.price()) }));
  });

  ngAfterViewInit(): void {
    if (typeof ResizeObserver === 'undefined') return;
    const observer = new ResizeObserver(([entry]) => {
      const width = Math.round(entry.contentRect.width);
      if (width > 0) this.width.set(width);
    });
    observer.observe(this.box().nativeElement);
    this.destroyRef.onDestroy(() => observer.disconnect());
  }

  protected readonly dayLabel = (index: number): string => this.time(index, true);

  /** Beginn einer Kerze in Millisekunden, auch hinter der letzten. */
  private at(index: number): number {
    const { timeframe, candles } = this.view();
    const last = candles.time.length - 1;
    // Zwischen den Kerzen können Handelspausen liegen; hinter der letzten zählt nur noch die Dauer.
    return (candles.time[Math.min(Math.max(0, index), last)] + Math.max(0, index - last) * seconds[timeframe]) * 1000;
  }

  /** Stunden in der Zeit des Geräts, Tage und Wochen in UTC wie an der Börse. */
  private time(index: number, long: boolean): string {
    const at = new Date(this.at(Math.max(0, index)));
    return seconds[this.view().timeframe] >= 86_400 ? daily.format(at) : (long ? hourlyLong : hourly).format(at);
  }

  private readonly axis = (v: number): string => this.price()(v).replace(/\u00a0[$€]$/, '');

  private zoneEnd(z: TurnZone, last: number): number {
    // Eine offene Zone gilt weiter, bis der Kurs sie verlässt.
    return z.confirmed ?? z.broken ?? (last - z.to <= 20 ? last + AHEAD : z.to);
  }

  private key(p: ChartPattern | null): string {
    return p ? patternKey(p) : '';
  }

  private indexAt(clientX: number): number {
    const box = this.box().nativeElement;
    const { from, to } = this.span();
    return from + Math.min(1, Math.max(0, ((clientX - box.getBoundingClientRect().left) / zoomOf(box) - PAD.left) / this.plotWidth())) * (to - from);
  }
}
