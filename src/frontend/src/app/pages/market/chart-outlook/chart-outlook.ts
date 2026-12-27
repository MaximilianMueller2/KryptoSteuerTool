import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ChartApi, ChartStudy, ChartSummary } from '../../../core/api/chart-api';
import { formatPrice } from '../../../core/charts/scales';
import { poll } from '../../../core/live/poll';
import { NEEDED, PATTERNS, TRENDS, VERDICTS, hitRate, patternReading, studyRow, timeframeName, turnSummary, zoneReading } from '../chart-readings';

const REFRESH_MS = 60_000;

/** Boden oder Top? Der Chart eines Coins auf kurzen und langen Zeitebenen, samt der Muster, die gerade laufen. */
@Component({
  selector: 'ks-chart-outlook',
  imports: [MatIconModule, RouterLink],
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
  protected readonly rows = computed(() => this.list()!.map((s) => ({
    id: s.timeframe, name: timeframeName(s.timeframe), horizon: s.timeframe === '1h' || s.timeframe === '4h' ? 'kurz' : 'lang', trend: { ...TRENDS[s.trend.state], state: s.trend.state },
    bottom: s.bottom.length, top: s.top.length, zones: [s.bottomZone, s.topZone].filter((z) => z !== null).map((z) => `${z.isTop ? 'Top' : 'Boden'} ${zoneReading(z)}`),
    support: s.support === null ? '–' : formatPrice(s.support), resistance: s.resistance === null ? '–' : formatPrice(s.resistance),
  })));
  protected readonly patterns = computed(() => this.list()!.flatMap((s) => s.patterns.map((p) => {
    const record = studyRow(this.study(), s.timeframe, p.id, p.up);
    return { timeframe: timeframeName(s.timeframe), name: PATTERNS[p.id].name, up: p.up, reading: patternReading(p), rate: record && record.verdict !== 'few' ? hitRate(record) : '', verdict: VERDICTS[record?.verdict ?? 'few'].name };
  })));

  constructor() {
    poll(REFRESH_MS, () => this.api.summary(this.symbol()), (s) => this.list.set(s));
  }

  ngOnInit(): void {
    this.api.study().subscribe({ next: (s) => this.study.set(s), error: () => undefined });
    this.api.summary(this.symbol()).subscribe({ next: (s) => this.list.set(s), error: () => this.failed.set(true) });
  }
}
