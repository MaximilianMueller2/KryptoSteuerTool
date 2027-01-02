import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { BitcoinApi, BitcoinPrice, BitcoinView } from '../../../core/api/bitcoin-api';
import { PageView, currentParts, currentView, grouped, partsOf } from '../../../core/navigation/current-view';
import { ViewPart } from '../../../core/navigation/view-part/view-part';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { poll } from '../../../core/live/poll';
import { remembered } from '../../../core/live/remembered';
import { BrokenSources } from '../../market/broken-sources/broken-sources';
import { gapsOf } from '../../market/broken-sources/source-topics';
import { FredAccess } from '../../market/fred-access/fred-access';
import { FRED } from '../../../core/api/fred-api';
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
import { IndicatorOverview } from '../indicator-overview/indicator-overview';
import { KeyFigures } from '../key-figures/key-figures';
import { LiquidationMap } from '../liquidation-map/liquidation-map';
import { RainbowChart } from '../rainbow-chart/rainbow-chart';
import { TrendCharts } from '../trend-charts/trend-charts';
import { ValueIndicators } from '../../indicators/value-indicators/value-indicators';
import { YearMultiplier } from '../year-multiplier/year-multiplier';

/** So oft lädt die geöffnete Seite alle Schaubilder nach. */
const REFRESH_MS = 60_000;
/** Solange der Server im Hintergrund lädt, erscheint neuer Stand in diesem Abstand. */
const LOADING_MS = 2_000;
/** Abstand der Kursabfragen. */
const PRICE_MS = 2_000;

/** Dieselben vier Ansichten wie bei allen Werten; verwandte Indikatoren stehen darin untereinander. */
const VIEWS: PageView[] = [
  ...grouped('Überblick', [
    { id: 'ueberblick', label: 'Überblick' },
    { id: 'bilanz', label: 'Trefferquote', question: 'Welche bekannten Signale halfen früher wirklich, und welche nicht?' },
  ]),
  ...grouped('Bewertung', [
    { id: 'bewertung', label: 'Bewertung', question: 'Ist Bitcoin gemessen an seiner Geschichte teuer oder günstig?' },
    { id: 'zyklus', label: 'Zyklus', question: 'Wo steht Bitcoin in seinem Vierjahreszyklus, und wie liefen die früheren?' },
  ]),
  ...grouped('Trend', [
    { id: 'trend', label: 'Trend', question: 'Zeigt die Richtung nach oben oder unten, und dreht sie gerade?' },
    { id: 'momentum', label: 'Schwung', question: 'Wie viel Schwung steckt gerade darin, und ist er übertrieben? RSI, MACD und Bollinger Bands.' },
    { id: 'muster', label: 'Chartmuster', question: 'Welche Muster erkennt die App gerade in den Kerzen? Auch für andere Coins.' },
  ]),
  ...grouped('Stimmung & Umfeld', [
    { id: 'stimmung', label: 'Stimmung und Notenbank', question: 'Wie gierig sind die Anleger, und was macht die US-Notenbank?' },
    { id: 'hebel', label: 'Gehebelte Wetten', question: 'Bei welchen Kursen würden viele gehebelte Wetten zwangsweise geschlossen?' },
  ]),
];

/** Eigene Ansichten von Bitcoin innerhalb der Indikatoren: erst der gespeicherte Stand, dann frische Marktdaten. Der Kurs läuft im Sekundentakt, alles Übrige jede Minute. */
@Component({
  selector: 'ks-bitcoin-page',
  imports: [FredAccess, BalancedPrice, BrokenSources, FedBalance, HikeRoi, MonthlyReturns, MovingAverages, ChartAnalysis, CycleComparison, CycleSpiral, FearGreed, FedRate, IndicatorOverview, KeyFigures, LiquidationMap, MatButtonModule, MatIconModule, RainbowChart, TrendCharts, ValueIndicators, ViewPart, ViewTabs, YearMultiplier],
  templateUrl: './bitcoin-page.html',
})
export class BitcoinPage implements OnInit {
  private readonly api = inject(BitcoinApi);
  private readonly destroyRef = inject(DestroyRef);

  private waiting: ReturnType<typeof setTimeout> | undefined;

  protected readonly view = remembered<BitcoinView>('bitcoin');
  private readonly price = signal<BitcoinPrice | null>(null);
  /** Stand mit dem neuesten Kurs; nur für Teile, die ihn direkt zeigen, damit nicht alle Schaubilder ständig neu entstehen. */
  protected readonly live = computed(() => {
    const [v, price] = [this.view(), this.price()];
    return v && price && (!v.price || price.atUtc > v.price.atUtc) ? { ...v, price } : v;
  });
  protected readonly views = VIEWS;
  protected readonly topics = partsOf(VIEWS).slice(1);
  protected readonly current = currentView(() => VIEWS);
  protected readonly parts = currentParts(() => VIEWS);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly ready = computed(() => !!this.view()?.start);
  protected readonly hasBalanced = computed(() => !!this.view()?.lines.balanced.some((v) => v !== null));
  /** Quellen, die beim letzten Abruf nicht geantwortet haben. FRED hat einen eigenen Hinweis. */
  /** Jede Quelle einmal, auch wenn sie mehrere Reihen liefert. */
  protected readonly priceSources = computed(() => [...new Map((this.view()?.sources ?? []).filter((s) => s.id.startsWith('btc')).map((s) => [s.provider, s])).values()]);
  protected readonly gaps = computed(() => gapsOf((this.view()?.sources ?? []).filter((s) => s.provider !== FRED)));

  constructor() {
    poll(PRICE_MS, () => (this.ready() ? this.api.price() : null), (p) => this.price.set(p));
    poll(REFRESH_MS, () => (this.refresh(), null), () => undefined);
    this.destroyRef.onDestroy(() => clearTimeout(this.waiting));
  }

  ngOnInit(): void {
    this.refresh();
  }

  /** Eine langsame Quelle hält die Seite nicht auf: Der Stand steht schon da, der neue folgt. */
  private take(v: BitcoinView): void {
    if (v.start || !this.view()) this.view.set(v);
    this.failed.set(false);
    if (!v.refreshing) return this.loading.set(false);
    this.waiting = setTimeout(() => this.api.view().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({ next: (n) => this.take(n), error: () => this.loading.set(false) }), LOADING_MS);
  }

  protected refresh(again = false): void {
    if (this.loading()) return;
    this.loading.set(true);
    this.api.refresh(again).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (v) => this.take(v),
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }
}
