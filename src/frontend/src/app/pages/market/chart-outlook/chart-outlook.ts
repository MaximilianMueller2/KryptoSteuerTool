import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ChartApi, ChartPattern, ChartStudy, ChartSummary } from '../../../core/api/chart-api';
import { formatPrice } from '../../../core/charts/scales';
import { Segments } from '../../../core/charts/segments/segments';
import { poll } from '../../../core/live/poll';
import { NEEDED, PATTERNS, TRENDS, VERDICTS, hitRate, patternReading, studyRow, timeframeName, turnSummary, zoneReading } from '../chart-readings';

const REFRESH_MS = 60_000;
/** So viele Muster stehen zuerst da. */
const FIRST = 4;

/** Lage zwischen zwei Kursen in Prozent, am Rand abgeschnitten. */
const share = (price: number, low: number, high: number): number => Math.min(100, Math.max(0, ((price - low) / (high - low)) * 100));

/** Weg eines Musters von links (hinfällig) nach rechts (Ziel), mit Auslöser und aktuellem Kurs dazwischen. */
function track(p: ChartPattern, price: number) {
  if (p.stop === null || p.target === null || p.stop === p.target) return null;
  return { stop: formatPrice(p.stop), target: formatPrice(p.target), trigger: share(p.trigger, p.stop, p.target), now: share(price, p.stop, p.target) };
}

/** Boden oder Top? Der Chart eines Coins auf kurzen und langen Zeitebenen, samt der Muster, die gerade laufen. */
@Component({
  selector: 'ks-chart-outlook',
  imports: [MatButtonModule, MatIconModule, RouterLink, Segments],
  templateUrl: './chart-outlook.html',
  styleUrl: './chart-outlook.scss',
})
export class ChartOutlook implements OnInit {
  private readonly api = inject(ChartApi);

  /** Steht je Coin fest; die Seite baut den Baustein beim Wechsel neu auf. */
  readonly symbol = input('BTC');

  protected readonly needed = NEEDED;
  protected readonly list = signal<ChartSummary[] | null>(null);
  protected readonly study = signal<ChartStudy | null>(null);
  protected readonly failed = signal(false);

  protected readonly summary = computed(() => turnSummary(this.list()!));
  protected readonly frames = computed(() => this.list()!.map((s) => ({
    id: s.timeframe, name: timeframeName(s.timeframe), trend: { ...TRENDS[s.trend.state], state: s.trend.state },
    signs: [{ name: 'Boden', on: s.bottom.length, color: 'var(--ks-high)' }, { name: 'Top', on: s.top.length, color: 'var(--ks-low)' }],
    zones: [s.bottomZone, s.topZone].filter((z) => z !== null).map((z) => `${z.isTop ? 'Top' : 'Boden'} ${zoneReading(z)}`),
    support: s.support === null ? null : formatPrice(s.support), resistance: s.resistance === null ? null : formatPrice(s.resistance),
    at: s.support === null || s.resistance === null ? null : share(s.price, s.support, s.resistance),
  })));
  /** Lange Zeitebenen zuerst, sie sagen mehr als kurze. */
  protected readonly patterns = computed(() => [...this.list()!].reverse().flatMap((s) => s.patterns.map((p) => {
    const record = studyRow(this.study(), s.timeframe, p.id, p.up);
    return { timeframe: timeframeName(s.timeframe), name: PATTERNS[p.id].name, about: PATTERNS[p.id].about, up: p.up, track: track(p, s.price), reading: patternReading(p), rate: record && record.verdict !== 'few' ? hitRate(record) : '', verdict: VERDICTS[record?.verdict ?? 'few'].name };
  })));

  protected readonly all = signal(false);
  protected readonly shown = computed(() => (this.all() ? this.patterns() : this.patterns().slice(0, FIRST)));

  constructor() {
    poll(REFRESH_MS, () => this.api.summary(this.symbol()), (s) => this.list.set(s));
  }

  ngOnInit(): void {
    this.api.study().subscribe({ next: (s) => this.study.set(s), error: () => undefined });
    this.api.summary(this.symbol()).subscribe({ next: (s) => this.list.set(s), error: () => this.failed.set(true) });
  }
}
