import { Component, OnInit, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { ChoiceOption, ChoicePicker } from '../../../core/choice/choice';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Subscription } from 'rxjs';
import { AssetChart, ChartApi, ChartCoin, ChartKind, ChartPattern, ChartStudy, ChartView, TimeframeId } from '../../../core/api/chart-api';
import { LastSeen } from '../../../core/live/remembered';
import { poll } from '../../../core/live/poll';
import { CandleChart, Layer } from '../candle-chart/candle-chart';
import { NEEDED, SIGNS, TIMEFRAMES, TRENDS, gapReading, patternKey, timeframeName } from '../chart-readings';
import { ChartDetails } from '../chart-details/chart-details';
import { chartGlance, shortList, theories } from '../chart-theories';
import { TheoryList } from '../theory-list/theory-list';
import { ounceNote } from '../worlds';

const REFRESH_MS = 30_000;
/** Im Überblick sind nur Zonen eingezeichnet, und nur, wenn eine Theorie darauf beruht. */
const NO_LAYERS: ReadonlySet<Layer> = new Set();
const ZONES_ONLY: ReadonlySet<Layer> = new Set<Layer>(['zones']);

/** Chartanalyse eines Coins, Aktienmarkts, Rohstoffs oder einer Aktie: im Überblick die Lage und mögliche Fortsetzungen, in den Details alle Funde und die Rückrechnung. */
@Component({
  selector: 'ks-chart-analysis',
  imports: [CandleChart, ChartDetails, ChoicePicker, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, TheoryList],
  templateUrl: './chart-analysis.html',
  styleUrl: './chart-analysis.scss',
})
export class ChartAnalysis implements OnInit {
  private readonly api = inject(ChartApi);
  private request?: Subscription;

  readonly kind = input<ChartKind>('coins');
  /** Fester Wert der Seite; ohne ihn wählt man hier einen Coin. */
  readonly value = input<{ id: string; name: string } | null>(null);

  protected readonly timeframes = TIMEFRAMES;
  protected readonly layerNames: ChoiceOption<Layer>[] = [
    { id: 'zones', label: 'Tief- und Hochzonen' }, { id: 'patterns', label: 'Muster' }, { id: 'structure', label: 'Hochs und Tiefs' }, { id: 'levels', label: 'Unterstützung und Widerstand' },
    { id: 'signals', label: 'Candlesticks' }, { id: 'past', label: 'Vergangenes' },
  ];
  protected readonly shown = computed(() => [...this.layers()]);

  private readonly seen = inject(LastSeen).values;
  protected readonly coins = signal<ChartCoin[]>([{ symbol: 'BTC', name: 'Bitcoin' }]);
  private readonly coin = signal('BTC');
  protected readonly symbol = computed(() => this.value()?.id ?? this.coin());
  protected readonly timeframe = signal<TimeframeId>('4h');
  /** Vom Nutzer gewählt; sonst weicht die App auf kürzere Kerzen aus, wenn es für 4 Stunden noch zu wenige gibt. */
  private chosen = false;
  protected readonly layers = signal<ReadonlySet<Layer>>(new Set<Layer>(['zones', 'patterns', 'structure', 'levels']));
  protected readonly view = signal<ChartView | null>(null);
  protected readonly study = signal<ChartStudy | null>(null);
  protected readonly selected = signal<ChartPattern | null>(null);
  protected readonly details = signal(false);
  /** Schlüssel der gewählten Theorie im Überblick. */
  protected readonly picked = signal<string | null>(null);
  /** Warum es keinen Chart gibt. */
  protected readonly gap = signal<string | null>(null);
  /** Auf keiner Zeitebene gibt es einen Chart. */
  protected readonly none = signal(false);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  private readonly all = computed(() => theories(this.view()!, this.study()));
  protected readonly theories = computed(() => shortList(this.all()));
  protected readonly glance = computed(() => chartGlance(this.view()!, this.all()));
  private readonly theory = computed(() => this.theories().find((t) => t.key === this.picked()) ?? null);
  protected readonly drawn = computed(() => {
    if (this.details()) return { theories: [], selected: this.selected(), layers: this.layers() };
    const t = this.theory();
    return { theories: t ? [t] : this.theories(), selected: t?.pattern ?? null, layers: t?.isZone ? ZONES_ONLY : NO_LAYERS };
  });
  /** Boden und Top als Punkte: wie viele der sechs Anzeichen gerade erfüllt sind. */
  protected readonly turns = computed(() => [{ id: 'bottom', name: 'Boden', count: this.view()!.bottom.length }, { id: 'top', name: 'Top', count: this.view()!.top.length }]
    .map((t) => ({ ...t, reached: t.count >= NEEDED, dots: SIGNS.map((_, i) => i < t.count) })));

  /** Woher die Kurse kommen und wofür sie gelten. */
  protected readonly origin = computed(() => {
    const v = this.view();
    if (this.kind() === 'coins') return { name: 'Binance', url: 'https://www.binance.com/', text: 'Kurse in USDT, das hier als US-Dollar gilt.' };
    const money = v?.unit === 'points' ? 'In Punkten' : `${v?.unit === 'usd' ? 'In US-Dollar' : 'In Euro, die ganze Reihe zum heutigen Wechselkurs'}${v?.per ? `, je ${v.per}` : ', je Anteil'}`;
    return { name: 'OKX', url: 'https://www.okx.com/', text: `Terminkontrakt, der dem Kurs ungefähr folgt. ${money}. Gezählt werden nur Kerzen aus den Handelszeiten der Börse in New York.` };
  });
  protected readonly gram = computed(() => (this.view()?.unit === 'eur' ? ounceNote(this.view()!.price, this.view()!.per) : null));

  protected readonly trend = computed(() => {
    const { state, broken } = this.view()!.trend;
    return { icon: TRENDS[state].icon, name: broken ? `${TRENDS[state].name} gebrochen` : TRENDS[state].name };
  });
  protected readonly label = computed(() => `${this.value()?.name ?? this.coins().find((c) => c.symbol === this.symbol())?.name ?? this.symbol()}, Kerzen zu ${timeframeName(this.timeframe())}`);

  constructor() {
    poll(REFRESH_MS, () => (this.view() && !this.loading() ? this.api.view(this.kind(), this.symbol(), this.timeframe()) : null), ({ view: v }) => {
      // Zwischen Anfrage und Antwort kann eine andere Auswahl getroffen worden sein.
      if (v && v.symbol === this.symbol() && v.timeframe === this.timeframe()) this.show(v);
    });
    effect(() => {
      this.symbol();
      this.timeframe();
      untracked(() => this.load());
    });
  }

  ngOnInit(): void {
    if (!this.value()) this.api.coins().subscribe({ next: (c) => this.coins.set(c), error: () => undefined });
    this.api.study(this.kind()).subscribe({ next: (s) => this.study.set(s), error: () => undefined });
  }

  protected pickCoin(symbol: string): void {
    this.coin.set(symbol);
  }

  protected pickTimeframe(timeframe: TimeframeId): void {
    this.chosen = true;
    this.timeframe.set(timeframe);
  }

  protected toggle(layer: Layer): void {
    const layers = new Set(this.layers());
    if (!layers.delete(layer)) layers.add(layer);
    this.layers.set(layers);
  }

  protected load(): void {
    this.request?.unsubscribe();
    this.loading.set(true);
    this.failed.set(false);
    this.gap.set(null);
    this.none.set(false);
    // Gleich, nicht erst mit der Antwort: Bis dahin kann im gemerkten Stand schon etwas Neues gewählt sein.
    this.selected.set(null);
    this.picked.set(null);
    const known = this.seen.get(this.key());
    // Bis zur Antwort bleibt der alte Chart stehen, aber nie der eines anderen Werts.
    if (known) this.view.set(known as ChartView);
    else if (this.view()?.symbol !== this.symbol()) this.view.set(null);
    this.request = this.api.view(this.kind(), this.symbol(), this.timeframe()).subscribe({
      next: (chart: AssetChart) => {
        const v = chart.view;
        this.loading.set(false);
        if (!v) {
          this.view.set(null);
          if (chart.gap === 'TooFew' && !this.chosen && this.timeframe() === '4h') return this.timeframe.set('1h');
          this.none.set(chart.gap !== 'TooFew');
          this.gap.set(gapReading(chart, this.kind(), this.timeframe()));
          return;
        }
        this.show(v);
      },
      error: () => {
        // Lieber nichts zeigen als den Verlauf eines anderen Coins.
        if (!known) this.view.set(null);
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  private key(): string {
    return `chart-${this.kind()}-${this.symbol()}-${this.timeframe()}`;
  }

  private show(v: ChartView): void {
    this.seen.set(this.key(), v);
    const chosen = this.selected();
    if (chosen) this.selected.set(v.patterns.find((p) => patternKey(p) === patternKey(chosen)) ?? null);
    this.view.set(v);
  }
}
