import { Component, DestroyRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { ChoiceOption, ChoicePicker } from '../../../core/choice/choice';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { Subscription } from 'rxjs';
import { WeekCandles } from '../../../core/api/bitcoin-api';
import { ForecastApi, ForecastView, PriceBox } from '../../../core/api/forecast-api';
import { maName, movingAverage } from '../../../core/charts/averages';
import { MA_COLORS, MaPicker } from '../../../core/charts/ma-picker/ma-picker';
import { MaSettings } from '../../../core/charts/ma-settings';
import { addDays, daysBetween, formatDay, formatMonth, formatUsdShort, monthSpan } from '../../../core/charts/scales';
import { Span } from '../../../core/charts/span';
import { ChartBand, ChartBox, Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { PHASES, yearRanges } from '../cycle-years';
import { chance, roughUsd, zoneName } from '../forecast-readings';

type Extra = 'phases' | 'grind' | 'averages';
type Range = 'low' | 'high' | 'cycle' | 'all';

/** Rot kommt am ehesten, Grün ist der extremste Kurs. Gilt für Tief und Hoch. */
const STEPS = [{ tone: 'likely', name: 'am ehesten', color: 'var(--ks-low)', adjective: 'roten' }, { tone: 'middle', name: 'besser', color: 'var(--ks-mid)', adjective: 'gelben' }, { tone: 'best', name: 'im besten Fall', color: 'var(--ks-high)', adjective: 'grünen' }];
const period = (box: PriceBox): string => monthSpan(box.start, box.end);
/** So viele Tage zeigt „Zyklus“ vor heute. */
const CYCLE_DAYS = 4.6 * 365;
const GRIND = 'color-mix(in srgb, var(--mat-sys-on-surface) 18%, transparent)';

/** Wochenkerzen mit Bereichen für Tief und Hoch des Zyklus, dazu dessen Phasen als Kästen. */
@Component({
  selector: 'ks-price-boxes',
  imports: [ChartCard, ChoicePicker, MaPicker, MatButtonModule, MatButtonToggleModule, MatIconModule, TimeChart],
  templateUrl: './price-boxes.html',
  styleUrl: './price-boxes.scss',
})
export class PriceBoxes {
  readonly view = input.required<ForecastView>();

  private readonly api = inject(ForecastApi);
  private readonly settings = inject(MaSettings);
  protected readonly candles = signal<WeekCandles | null>(null);
  protected readonly failed = signal(false);
  protected readonly axis = formatUsdShort;
  protected readonly extras = signal<Extra[]>(['phases', 'grind']);
  /** Was sich im Schaubild zusätzlich einblenden lässt. */
  protected readonly shown = computed<ChoiceOption<Extra>[]>(() => [
    { id: 'phases', label: 'Zyklusphasen' }, ...(this.view().grind?.past?.length ? [{ id: 'grind' as const, label: 'Zermürbende Phasen' }] : []), { id: 'averages', label: 'Moving Averages' },
  ]);
  protected readonly range = signal<Range>('cycle');
  /** Selbst gewählter Ausschnitt; er geht dem Knopf vor. */
  protected readonly own = signal<Choice | null>(null);

  protected readonly coin = computed(() => this.view().coin);
  private readonly symbol = computed(() => this.coin().symbol);
  private request?: Subscription;
  /** Andere Coins folgen Bitcoins Zyklus. */
  protected readonly follows = computed(() => this.coin().symbol !== 'BTC');
  protected readonly start = computed(() => this.candles()!.start);
  protected readonly series = computed(() => ({ every: 7, ...this.candles()! }));
  protected readonly today = computed(() => this.candles()!.days.length - 1);
  /** Bis kurz nach dem letzten Bereich, höchstens so weit die Prognose reicht. */
  protected readonly last = computed(() => Math.min(this.today() + this.view().outlook.models[0].bands.p50.length - 1, Math.max(this.today() + 90, ...this.view().boxes.map((b) => this.at(b.end) + 150))));
  protected readonly lines = computed(() => [
    { name: this.coin().name, color: 'var(--ks-price)', values: this.candles()!.days },
    ...(this.extras().includes('averages') ? this.settings.list().map((s, i) => ({ name: maName(s), color: MA_COLORS[i], values: movingAverage(this.candles()!.days, s) })) : []),
  ]);
  protected readonly events = computed(() => [{ index: this.today(), label: 'heute' }]);

  /** Zeiten, in denen Bitcoin im Bullenmarkt korrigierte. */
  protected readonly bands = computed<ChartBand[]>(() => (this.extras().includes('grind') ? (this.view().grind?.past ?? []) : []).map((g) => ({ name: 'Zermürbende Phase', color: GRIND, from: this.at(g.from), to: this.at(g.to) })).filter((b) => b.from >= 0));

  protected readonly boxes = computed<ChartBox[]>(() => [...(this.extras().includes('phases') ? this.years() : []), ...this.steps().map(({ box, step, key }) => ({
    key, label: zoneName(box.from, box.to), color: step.color, from: this.at(box.start), to: this.at(box.end), low: box.from, high: box.to,
  }))]);

  /** Bisherige Jahre mit ihrer Spanne, künftige mit dem Bereich, in dem die Hälfte der Verläufe liegt. */
  private readonly years = computed<ChartBox[]>(() => {
    const c = this.candles()!;
    const bands = this.view().outlook.models[0].bands;
    const past = yearRanges(c.close.length, (i) => addDays(c.start, i * 7), (i) => c.low[i], (i) => c.high[i]);
    const now = past[past.length - 1].year;
    const ahead = yearRanges(this.last() - this.today() + 1, (i) => addDays(c.start, this.today() + i), (i) => bands.p25[i], (i) => bands.p75[i]).filter((y) => y.year > now);
    return [...past, ...ahead].map((y) => ({
      key: String(y.year), label: PHASES[y.phase].name, color: PHASES[y.phase].color, soft: true, below: y.year > now, low: y.low, high: y.high, from: Math.max(0, this.at(`${y.year}-01-01`)), to: Math.min(this.last(), this.at(`${y.year + 1}-01-01`)),
    }));
  });

  private readonly steps = computed(() => [false, true].flatMap((sell) => this.view().boxes.filter((b) => b.isSell === sell).map((box, i) => ({ box, step: STEPS[i], key: `${sell ? 'sell' : 'buy'}-${i}` }))));
  protected readonly groups = computed(() => [{ id: 'buy', name: 'Mögliches Tief', icon: 'south_east', sell: false }, { id: 'sell', name: 'Mögliches Hoch', icon: 'north_east', sell: true }].map((g) => {
    const steps = this.steps().filter((s) => s.box.isSell === g.sell);
    return { ...g, when: steps.length ? period(steps[0].box) : '', rows: steps.map(({ box, step }) => ({ ...step, price: zoneName(box.from, box.to), ...this.state(box) })) };
  }).filter((g) => g.rows.length > 0));

  /** Tief und Hoch in zeitlicher Folge, dazu, in welchem Bereich der Kurs gerade liegt. */
  protected readonly reading = computed(() => {
    const { boxes, outlook: { day, price } } = this.view();
    const [first, second] = [false, true].flatMap((sell) => boxes.find((b) => b.isSell === sell) ?? []).sort((a, b) => a.start.localeCompare(b.start));
    const inside = this.steps().find((s) => price >= s.box.from && price <= s.box.to && day >= s.box.start && day <= s.box.end);
    const name = (b: PriceBox) => (b.isSell ? 'Hoch' : 'Tief');
    return [
      `Nach ${this.follows() ? 'Bitcoins' : 'dem'} Vierjahreszyklus ${first.start <= day ? 'liegt' : 'folgt'} das ${name(first)} im Zeitraum ${period(first)}${second ? `, das nächste ${name(second)} ${period(second)}` : ''}.`,
      inside ? `Der Kurs liegt gerade im ${inside.step.adjective} ${inside.box.isSell ? 'Bereich für das Hoch' : 'Bereich für das Tief'}.` : '',
    ].join(' ').trim();
  });
  /** Bisherige Hochs gegenüber dem, was der Zyklus erwarten ließ. */
  protected readonly tops = computed(() => (this.view().outlook.cycle?.checks ?? []).filter((c) => c.isTop && !c.open).map((c) => `${c.day.slice(0, 4)}: ${roughUsd(c.expected)} erwartet, ${roughUsd(c.actual)} erreicht`).join('; '));

  private readonly spans = computed<Record<Range, Span>>(() => ({
    low: this.around(false),
    high: this.around(true),
    cycle: { from: this.today() - CYCLE_DAYS, to: this.last() },
    all: { from: 0, to: this.last() },
  }));
  protected readonly choice = computed<Choice>(() => this.own() ?? { span: this.spans()[this.range()] });

  constructor() {
    // Die Karte bleibt beim Wechsel des Coins stehen; seine Kerzen und der Ausschnitt gelten nur für ihn.
    effect(() => {
      this.symbol();
      untracked(() => {
        this.candles.set(null);
        this.own.set(null);
        this.load();
      });
    });
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
  }

  protected load(): void {
    this.failed.set(false);
    this.request?.unsubscribe();
    this.request = this.api.candles(this.symbol()).subscribe({
      next: (c) => {
        this.candles.set(c);
        this.failed.set(!c);
      },
      error: () => this.failed.set(true),
    });
  }

  protected show(range: Range): void {
    this.range.set(range);
    this.own.set(null);
  }

  /** Ein Bereich mit einem halben Jahr davor und danach. */
  private around(sell: boolean): Span {
    const boxes = this.view().boxes.filter((b) => b.isSell === sell);
    return boxes.length ? { from: this.at(boxes[0].start) - 240, to: Math.min(this.last(), this.at(boxes[0].end) + 150) } : { from: this.today() - CYCLE_DAYS, to: this.last() };
  }

  private state(box: PriceBox): { status: string; about: string } {
    if (box.touched) return { status: 'erreicht', about: `am ${formatDay(box.touched)}` };
    const until = `bis ${formatMonth(box.end)}`;
    if (box.year === null) return { status: `${chance(box.chance)} Chance`, about: until };
    return { status: `${chance(box.year)} Chance`, about: `binnen eines Jahres; ${box.end < this.view().outlook.day ? `${until} nicht erreicht` : `${until} ${chance(box.chance)}`}` };
  }

  private readonly at = (day: string): number => daysBetween(this.start(), day);

  protected toggle(id: Extra): void {
    this.extras.update((e) => (e.includes(id) ? e.filter((x) => x !== id) : [...e, id]));
  }
}
