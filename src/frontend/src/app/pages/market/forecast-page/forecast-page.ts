import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription, catchError, of, switchMap } from 'rxjs';
import { BitcoinApi } from '../../../core/api/bitcoin-api';
import { ForecastApi, ForecastCoin, ForecastView, ModelId } from '../../../core/api/forecast-api';
import { AiForecast } from '../ai-forecast/ai-forecast';
import { AiStatus } from '../ai-status/ai-status';
import { BuyZones } from '../buy-zones/buy-zones';
import { ChartOutlook } from '../chart-outlook/chart-outlook';
import { CycleStages } from '../cycle-stages/cycle-stages';
import { ForecastRecord } from '../forecast-record/forecast-record';
import { MODELS } from '../forecast-readings';
import { LevelChances } from '../level-chances/level-chances';
import { LiquidationTargets } from '../liquidation-targets/liquidation-targets';
import { PriceBoxes } from '../price-boxes/price-boxes';
import { PriceDrivers } from '../price-drivers/price-drivers';
import { PriceOutlook } from '../price-outlook/price-outlook';
import { PriceRanges } from '../price-ranges/price-ranges';
import { WaveCount } from '../wave-count/wave-count';

/** Prognose: Hoch und Tief des Zyklus, Kursspannen, Boden- und Top-Zonen, Muster und Elliott-Wellen, jeweils mit der bisherigen Trefferquote; auf Wunsch prüft und korrigiert eine KI die Spannen. */
@Component({
  selector: 'ks-forecast-page',
  imports: [AiForecast, AiStatus, BuyZones, ChartOutlook, CycleStages, ForecastRecord, LevelChances, LiquidationTargets, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, PriceBoxes, PriceDrivers, PriceOutlook, PriceRanges, WaveCount],
  templateUrl: './forecast-page.html',
  styleUrl: './forecast-page.scss',
})
export class ForecastPage implements OnInit {
  private readonly forecast = inject(ForecastApi);
  private readonly bitcoin = inject(BitcoinApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private request?: Subscription;

  protected readonly coins = signal<ForecastCoin[]>([{ symbol: 'BTC', name: 'Bitcoin' }]);
  protected readonly symbol = signal(this.route.snapshot.queryParamMap.get('coin')?.toUpperCase() ?? 'BTC');
  protected readonly name = computed(() => this.coins().find((c) => c.symbol === this.symbol())?.name ?? this.symbol());

  protected readonly view = signal<ForecastView | null>(null);
  protected readonly names = MODELS;
  protected readonly picked = signal<ModelId | null>(null);
  /** Eine frische Korrektur der KI steht vorn, danach die Rechnungen der App. */
  protected readonly models = computed(() => {
    const v = this.view();
    return v ? [...(v.ai?.model ? [v.ai.model] : []), ...v.outlook.models] : [];
  });
  /** Gewählte Rechnung; vorgegeben ist die erste. */
  protected readonly model = computed(() => this.models().find((m) => m.id === this.picked()) ?? this.models()[0]);
  protected readonly contradicting = computed(() => new Set(this.view()?.waves.map((w) => w.up)).size > 1);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  ngOnInit(): void {
    this.forecast.coins().subscribe({ next: (c) => this.coins.set(c), error: () => undefined });
    this.load();
  }

  protected pick(symbol: string): void {
    this.symbol.set(symbol);
    this.view.set(null);
    this.load();
    void this.router.navigate([], { relativeTo: this.route, queryParams: { coin: symbol === 'BTC' ? null : symbol }, replaceUrl: true });
  }

  /** Nach einer neuen oder gelöschten Analyse; die Seite bleibt dabei stehen. */
  protected reload(): void {
    this.forecast.view(this.symbol()).subscribe({ next: (v) => this.view.set(v ?? this.view()), error: () => undefined });
  }

  /** Bitcoin zeigt erst den gespeicherten Stand und rechnet nach, sobald neue Kurse da sind; die übrigen Coins lädt das Backend selbst nach. */
  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.request?.unsubscribe();
    const view = this.forecast.view(this.symbol());
    this.request = (this.symbol() !== 'BTC' ? view : view.pipe(
      catchError(() => of(null)),
      switchMap((v) => {
        this.view.set(v ?? this.view());
        return this.bitcoin.refresh();
      }),
      switchMap(() => view),
    )).subscribe({
      next: (v) => {
        this.view.set(v ?? this.view());
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }
}
