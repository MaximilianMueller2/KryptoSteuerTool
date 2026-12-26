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
import { formatDay } from '../../../core/charts/scales';
import { poll } from '../../../core/live/poll';
import { CandleChart, Layer } from '../candle-chart/candle-chart';
import { PATTERNS, TIMEFRAMES, TRENDS, VERDICTS, hitRate, patternKey, studyRow, timeframeName, trendReading, zoneRecord } from '../chart-readings';
import { PatternList } from '../pattern-list/pattern-list';
import { TurnSigns } from '../turn-signs/turn-signs';

const REFRESH_MS = 30_000;
/** Kerzensignale so vieler letzter Kerzen stehen in der Liste. */
const RECENT = 10;

/** Chartanalyse eines Coins: Kerzen mit Struktur, Mustern und Zonen, dazu die Rückrechnung. */
@Component({
  selector: 'ks-chart-analysis',
  imports: [CandleChart, MatButtonModule, MatButtonToggleModule, MatChipsModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, PatternList, TurnSigns],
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

  protected readonly coins = signal<ChartCoin[]>([{ symbol: 'BTC', name: 'Bitcoin' }]);
  protected readonly symbol = signal('BTC');
  protected readonly timeframe = signal<TimeframeId>('4h');
  protected readonly layers = signal<ReadonlySet<Layer>>(new Set<Layer>(['zones', 'patterns', 'structure', 'levels']));
  protected readonly view = signal<ChartView | null>(null);
  protected readonly study = signal<ChartStudy | null>(null);
  protected readonly selected = signal<ChartPattern | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  protected readonly trend = computed(() => {
    const t = this.view()!.trend;
    return { ...TRENDS[t.state], state: t.state, reading: trendReading(t) };
  });
  protected readonly label = computed(() => `${this.coins().find((c) => c.symbol === this.symbol())?.name ?? this.symbol()}, Kerzen zu ${timeframeName(this.timeframe())}`);
  /** Jüngste noch gültige Zone je Seite. */
  protected readonly bottomZone = computed(() => this.zone(false));
  protected readonly topZone = computed(() => this.zone(true));
  protected readonly bottomRecord = computed(() => zoneRecord(this.study(), this.timeframe(), false));
  protected readonly topRecord = computed(() => zoneRecord(this.study(), this.timeframe(), true));

  protected readonly signals = computed(() => {
    const v = this.view()!;
    const last = v.candles.close.length - 2;
    return v.signals.filter((s) => last - s.at < RECENT).reverse().map((s) => {
      const record = studyRow(this.study(), v.timeframe, s.id, s.up);
      const ago = last - s.at;
      return { name: PATTERNS[s.id].name, about: PATTERNS[s.id].about, up: s.up, when: ago === 0 ? 'letzte Kerze' : ago === 1 ? 'vor 1 Kerze' : `vor ${ago} Kerzen`, rate: hitRate(record), verdict: record ? VERDICTS[record.verdict].name : '' };
    });
  });

  /** Alle Muster dieser Zeitebene, beste zuerst. */
  protected readonly records = computed(() => (this.study()?.rows ?? []).filter((r) => r.timeframe === this.timeframe() && r.cases >= 30)
    .map((r) => ({
      id: `${r.id}-${r.up}`, name: PATTERNS[r.id].name, up: r.up, cases: r.cases, edge: r.right / r.cases - r.usual, rate: hitRate(r), verdict: VERDICTS[r.verdict].name,
      result: `${r.average >= 0 ? '+' : '−'}${Math.abs(Math.round(r.average * 100))}\u00a0€`,
    })).sort((a, b) => b.edge - a.edge));
  protected readonly studyUntil = computed(() => (this.study() ? formatDay(this.study()!.until) : ''));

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
    this.request = this.api.view(this.symbol(), this.timeframe()).subscribe({
      next: (v) => {
        this.selected.set(null);
        this.show(v);
        this.loading.set(false);
      },
      error: () => {
        // Lieber nichts zeigen als den Verlauf eines anderen Coins.
        this.view.set(null);
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  private show(v: ChartView): void {
    const chosen = this.selected();
    if (chosen) this.selected.set(v.patterns.find((p) => patternKey(p) === patternKey(chosen)) ?? null);
    this.view.set(v);
  }

  private zone(isTop: boolean) {
    const v = this.view()!;
    return [...v.zones].reverse().find((z) => z.isTop === isTop && z.broken === null && v.candles.close.length - 2 - z.to <= 30) ?? null;
  }
}
