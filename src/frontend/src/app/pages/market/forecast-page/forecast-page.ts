import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { catchError, of, switchMap } from 'rxjs';
import { BitcoinApi } from '../../../core/api/bitcoin-api';
import { ForecastApi, ForecastView, ModelId } from '../../../core/api/forecast-api';
import { AiForecast } from '../ai-forecast/ai-forecast';
import { ChartOutlook } from '../chart-outlook/chart-outlook';
import { CycleStages } from '../cycle-stages/cycle-stages';
import { DcaPlan } from '../dca-plan/dca-plan';
import { ForecastRecord } from '../forecast-record/forecast-record';
import { MODELS } from '../forecast-readings';
import { LevelChances } from '../level-chances/level-chances';
import { MarketPush } from '../market-push/market-push';
import { PriceOutlook } from '../price-outlook/price-outlook';
import { PriceRanges } from '../price-ranges/price-ranges';
import { WaveCount } from '../wave-count/wave-count';

/** Prognose: Hoch und Tief des Zyklus, Kursspannen, Boden- und Top-Zonen, Muster und Elliott-Wellen, jeweils mit der bisherigen Trefferquote; auf Wunsch prüft und korrigiert eine KI die Spannen. */
@Component({
  selector: 'ks-forecast-page',
  imports: [AiForecast, ChartOutlook, CycleStages, DcaPlan, ForecastRecord, LevelChances, MarketPush, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressBarModule, PriceOutlook, PriceRanges, WaveCount],
  templateUrl: './forecast-page.html',
  styleUrl: './forecast-page.scss',
})
export class ForecastPage implements OnInit {
  private readonly forecast = inject(ForecastApi);
  private readonly bitcoin = inject(BitcoinApi);

  protected readonly view = signal<ForecastView | null>(null);
  protected readonly names = MODELS;
  protected readonly picked = signal<ModelId | null>(null);
  /** Gewählte Rechnung; vorgegeben ist die Mischung, sie steht in der Antwort vorn. */
  protected readonly model = computed(() => {
    const models = this.view()?.outlook.models;
    return models?.find((m) => m.id === this.picked()) ?? models?.[0];
  });
  protected readonly contradicting = computed(() => new Set(this.view()?.waves.map((w) => w.up)).size > 1);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  ngOnInit(): void {
    this.load();
  }

  /** Zeigt erst den gespeicherten Stand und rechnet nach, sobald neue Kurse da sind. */
  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.forecast.view().pipe(
      catchError(() => of(null)),
      switchMap((v) => {
        this.view.set(v ?? this.view());
        return this.bitcoin.refresh();
      }),
      switchMap(() => this.forecast.view()),
    ).subscribe({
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
