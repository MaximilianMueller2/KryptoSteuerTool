import { Component, OnInit, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AssetCharts, ChartApi, ChartKind, ChartPattern, ChartStudy } from '../../../core/api/chart-api';
import { priceIn } from '../../../core/charts/scales';
import { Segments } from '../../../core/charts/segments/segments';
import { poll } from '../../../core/live/poll';
import { NEEDED, PATTERNS, TRENDS, VERDICTS, gapReading, hitRate, missingReading, patternReading, studyRow, timeframeName, turnSummary, zoneReading } from '../chart-readings';

const REFRESH_MS = 60_000;
/** So viele Muster stehen zuerst da. */
const FIRST = 4;

/** Lage zwischen zwei Kursen in Prozent, am Rand abgeschnitten. */
const share = (price: number, low: number, high: number): number => Math.min(100, Math.max(0, ((price - low) / (high - low)) * 100));

/** Weg eines Musters von links (hinfällig) nach rechts (Ziel), mit Auslöser und aktuellem Kurs dazwischen. */
function track(p: ChartPattern, price: number, formatPrice: (v: number) => string) {
  if (p.stop === null || p.target === null || p.stop === p.target) return null;
  return { stop: formatPrice(p.stop), target: formatPrice(p.target), trigger: share(p.trigger, p.stop, p.target), now: share(price, p.stop, p.target) };
}

/** Boden oder Top? Der Chart eines Coins, Aktienmarkts oder Rohstoffs auf kurzen und langen Zeitebenen, samt der Muster, die gerade laufen. */
@Component({
  selector: 'ks-chart-outlook',
  imports: [MatButtonModule, MatIconModule, RouterLink, Segments],
  templateUrl: './chart-outlook.html',
  styleUrl: './chart-outlook.scss',
})
export class ChartOutlook implements OnInit {
  private readonly api = inject(ChartApi);

  readonly kind = input<ChartKind>('coins');
  readonly symbol = input('BTC');

  protected readonly needed = NEEDED;
  private readonly charts = signal<AssetCharts | null>(null);
  protected readonly list = computed(() => this.charts()?.frames ?? null);
  private readonly price = computed(() => priceIn(this.charts()?.unit));
  /** Zeitebenen, die noch fehlen. */
  protected readonly missing = computed(() => (this.charts()?.missing ?? []).map(missingReading));
  protected readonly gap = computed(() => (this.charts()?.gap ? gapReading({ gap: this.charts()!.gap, candles: 0, needed: 0 }, this.kind(), '1d') : null));
  protected readonly path = computed(() => ({ coins: '/markt/krypto/indikatoren', stocks: '/markt/aktien/indikatoren', commodities: '/markt/rohstoffe/indikatoren', equities: '/markt/aktien/check' })[this.kind()]);
  protected readonly source = computed(() => (this.kind() === 'coins' ? 'Binance' : 'OKX'));
  protected readonly study = signal<ChartStudy | null>(null);
  protected readonly failed = signal(false);

  protected readonly summary = computed(() => turnSummary(this.list()!));
  protected readonly frames = computed(() => this.list()!.map((s) => ({
    id: s.timeframe, name: timeframeName(s.timeframe), trend: { ...TRENDS[s.trend.state], state: s.trend.state },
    signs: [{ name: 'Boden', on: s.bottom.length, color: 'var(--ks-high)' }, { name: 'Top', on: s.top.length, color: 'var(--ks-low)' }],
    zones: [s.bottomZone, s.topZone].filter((z) => z !== null).map((z) => `${z.isTop ? 'Top' : 'Boden'} ${zoneReading(z, this.charts()!.unit)}`),
    support: s.support === null ? null : this.price()(s.support), resistance: s.resistance === null ? null : this.price()(s.resistance),
    at: s.support === null || s.resistance === null ? null : share(s.price, s.support, s.resistance),
  })));
  /** Lange Zeitebenen zuerst, sie sagen mehr als kurze. */
  protected readonly patterns = computed(() => [...this.list()!].reverse().flatMap((s) => s.patterns.map((p) => {
    const record = studyRow(this.study(), s.timeframe, p.id, p.up);
    return { timeframe: timeframeName(s.timeframe), name: PATTERNS[p.id].name, about: PATTERNS[p.id].about, up: p.up, track: track(p, s.price, this.price()), reading: patternReading(p, this.charts()!.unit), rate: record && record.verdict !== 'few' ? hitRate(record) : '', verdict: VERDICTS[record?.verdict ?? 'few'].name };
  })));

  protected readonly all = signal(false);
  protected readonly shown = computed(() => (this.all() ? this.patterns() : this.patterns().slice(0, FIRST)));

  constructor() {
    let asked = '';
    const key = () => `${this.kind()}/${this.symbol()}`;
    // Zwischen Anfrage und Antwort kann ein anderer Wert gewählt worden sein.
    poll(REFRESH_MS, () => (this.gap() ? null : ((asked = key()), this.api.summary(this.kind(), this.symbol()))), (s) => asked === key() && this.charts.set(s));
    effect((done) => {
      const [kind, symbol] = [this.kind(), this.symbol()];
      untracked(() => {
        this.charts.set(null);
        this.failed.set(false);
      });
      const request = this.api.summary(kind, symbol).subscribe({ next: (s) => this.charts.set(s), error: () => this.failed.set(true) });
      done(() => request.unsubscribe());
    });
  }

  ngOnInit(): void {
    this.api.study(this.kind()).subscribe({ next: (s) => this.study.set(s), error: () => undefined });
  }
}
