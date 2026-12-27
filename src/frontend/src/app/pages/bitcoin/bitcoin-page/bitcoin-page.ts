import { Component, DOCUMENT, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { BitcoinApi, BitcoinPrice, BitcoinView } from '../../../core/api/bitcoin-api';
import { poll } from '../../../core/live/poll';
import { ChartAnalysis } from '../../market/chart-analysis/chart-analysis';
import { BalancedPrice } from '../balanced-price/balanced-price';
import { FedBalance } from '../fed-balance/fed-balance';
import { HikeRoi } from '../hike-roi/hike-roi';
import { MonthlyReturns } from '../monthly-returns/monthly-returns';
import { MovingAverages } from '../moving-averages/moving-averages';
import { CycleComparison } from '../cycle-comparison/cycle-comparison';
import { CycleSpiral } from '../cycle-spiral/cycle-spiral';
import { FearGreed } from '../fear-greed/fear-greed';
import { FedRate } from '../fed-rate/fed-rate';
import { KeyFigures } from '../key-figures/key-figures';
import { LiquidationMap } from '../liquidation-map/liquidation-map';
import { RainbowChart } from '../rainbow-chart/rainbow-chart';
import { TrendCharts } from '../trend-charts/trend-charts';

/** So oft lädt die geöffnete Seite alle Schaubilder nach. */
const REFRESH_MS = 60_000;
/** Abstand der Kursabfragen. */
const PRICE_MS = 2_000;

/** Bitcoin-Bereich: erst der gespeicherte Stand, dann frische Marktdaten. Der Kurs läuft im Sekundentakt, alles Übrige jede Minute. */
@Component({
  selector: 'ks-bitcoin-page',
  imports: [BalancedPrice, FedBalance, HikeRoi, MonthlyReturns, MovingAverages, ChartAnalysis, CycleComparison, CycleSpiral, FearGreed, FedRate, KeyFigures, LiquidationMap, MatButtonModule, MatIconModule, RainbowChart, TrendCharts],
  templateUrl: './bitcoin-page.html',
  styleUrl: './bitcoin-page.scss',
})
export class BitcoinPage implements OnInit {
  private readonly api = inject(BitcoinApi);
  private readonly document = inject(DOCUMENT);

  protected readonly view = signal<BitcoinView | null>(null);
  private readonly price = signal<BitcoinPrice | null>(null);
  /** Stand mit dem neuesten Kurs; nur für Teile, die ihn direkt zeigen, damit nicht alle Schaubilder ständig neu entstehen. */
  protected readonly live = computed(() => {
    const [v, price] = [this.view(), this.price()];
    return v && price && (!v.price || price.atUtc > v.price.atUtc) ? { ...v, price } : v;
  });
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly ready = computed(() => !!this.view()?.start);
  protected readonly hasBalanced = computed(() => !!this.view()?.lines.balanced.some((v) => v !== null));
  /** Quellen, die beim letzten Abruf nicht geantwortet haben. */
  protected readonly broken = computed(() => [...new Set((this.view()?.sources ?? []).filter((s) => s.error).map((s) => s.provider))]);

  constructor() {
    poll(PRICE_MS, () => (this.ready() ? this.api.price() : null), (p) => this.price.set(p));
    const timer = setInterval(() => {
      if (this.document.visibilityState === 'visible') this.refresh();
    }, REFRESH_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  ngOnInit(): void {
    this.api.view().subscribe({
      next: (v) => {
        if (v.start && !this.view()) this.view.set(v);
        this.refresh();
      },
      error: () => this.failed.set(true),
    });
  }

  protected refresh(): void {
    if (this.loading()) return;
    this.loading.set(true);
    this.api.refresh().subscribe({
      next: (v) => {
        this.view.set(v);
        this.failed.set(false);
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected scrollTo(id: string): void {
    this.document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }
}
