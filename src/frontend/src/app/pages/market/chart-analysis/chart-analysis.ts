import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Subscription } from 'rxjs';
import { ChartApi, ChartCoin, ChartPattern, ChartStudy, ChartView, TimeframeId } from '../../../core/api/chart-api';
import { LastSeen } from '../../../core/live/remembered';
import { poll } from '../../../core/live/poll';
import { CandleChart, Layer } from '../candle-chart/candle-chart';
import { NEEDED, SIGNS, TIMEFRAMES, TRENDS, patternKey, timeframeName } from '../chart-readings';
import { ChartDetails } from '../chart-details/chart-details';
import { chartGlance, shortList, theories } from '../chart-theories';
import { TheoryList } from '../theory-list/theory-list';

const REFRESH_MS = 30_000;
/** Im Überblick sind nur Zonen eingezeichnet, und nur, wenn eine Theorie darauf beruht. */
const NO_LAYERS: ReadonlySet<Layer> = new Set();
const ZONES_ONLY: ReadonlySet<Layer> = new Set<Layer>(['zones']);

/** Chartanalyse eines Coins: im Überblick die Lage und mögliche Fortsetzungen, in den Details alle Funde und die Rückrechnung. */
@Component({
  selector: 'ks-chart-analysis',
  imports: [CandleChart, ChartDetails, MatButtonModule, MatButtonToggleModule, MatChipsModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, TheoryList],
  templateUrl: './chart-analysis.html',
  styleUrl: './chart-analysis.scss',
})
export class ChartAnalysis implements OnInit {
  private readonly api = inject(ChartApi);
  private request?: Subscription;

  protected readonly timeframes = TIMEFRAMES;
  protected readonly layerNames: { id: Layer; name: string }[] = [
    { id: 'zones', name: 'Bottom & Top Zones' }, { id: 'patterns', name: 'Patterns' }, { id: 'structure', name: 'Market Structure' }, { id: 'levels', name: 'Support & Resistance' },
    { id: 'signals', name: 'Candlesticks' }, { id: 'past', name: 'Vergangenes' },
  ];

  private readonly seen = inject(LastSeen).values;
  protected readonly coins = signal<ChartCoin[]>([{ symbol: 'BTC', name: 'Bitcoin' }]);
  protected readonly symbol = signal('BTC');
  protected readonly timeframe = signal<TimeframeId>('4h');
  protected readonly layers = signal<ReadonlySet<Layer>>(new Set<Layer>(['zones', 'patterns', 'structure', 'levels']));
  protected readonly view = signal<ChartView | null>(null);
  protected readonly study = signal<ChartStudy | null>(null);
  protected readonly selected = signal<ChartPattern | null>(null);
  protected readonly details = signal(false);
  /** Schlüssel der gewählten Theorie im Überblick. */
  protected readonly picked = signal<string | null>(null);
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

  protected readonly trend = computed(() => {
    const { state, broken } = this.view()!.trend;
    return { icon: TRENDS[state].icon, name: broken ? `${TRENDS[state].name} gebrochen` : TRENDS[state].name };
  });
  protected readonly label = computed(() => `${this.coins().find((c) => c.symbol === this.symbol())?.name ?? this.symbol()}, Kerzen zu ${timeframeName(this.timeframe())}`);

  constructor() {
    poll(REFRESH_MS, () => (this.view() && !this.loading() ? this.api.view(this.symbol(), this.timeframe()) : null), (v) => {
      // Zwischen Anfrage und Antwort kann eine andere Auswahl getroffen worden sein.
      if (v.symbol === this.symbol() && v.timeframe === this.timeframe()) this.show(v);
    });
  }

  ngOnInit(): void {
    this.api.coins().subscribe({ next: (c) => this.coins.set(c), error: () => undefined });
    this.api.study().subscribe({ next: (s) => this.study.set(s), error: () => undefined });
    this.load();
  }

  protected pickCoin(symbol: string): void {
    this.symbol.set(symbol);
    this.load();
  }

  protected pickTimeframe(timeframe: TimeframeId): void {
    this.timeframe.set(timeframe);
    this.load();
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
    const known = this.seen.get(this.key());
    if (known) this.view.set(known as ChartView);
    this.request = this.api.view(this.symbol(), this.timeframe()).subscribe({
      next: (v) => {
        this.selected.set(null);
        this.picked.set(null);
        this.show(v);
        this.loading.set(false);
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
    return `chart-${this.symbol()}-${this.timeframe()}`;
  }

  private show(v: ChartView): void {
    this.seen.set(this.key(), v);
    const chosen = this.selected();
    if (chosen) this.selected.set(v.patterns.find((p) => patternKey(p) === patternKey(chosen)) ?? null);
    this.view.set(v);
  }
}
