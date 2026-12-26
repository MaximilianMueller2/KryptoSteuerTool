import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap } from 'rxjs';
import { BitcoinApi } from '../../../core/api/bitcoin-api';
import { ForecastApi, ForecastView } from '../../../core/api/forecast-api';
import { MarketTabs } from '../market-tabs/market-tabs';
import { PatternTable } from '../pattern-table/pattern-table';
import { PriceOutlook } from '../price-outlook/price-outlook';
import { WaveCount } from '../wave-count/wave-count';

/** Prognose: Kursspannen, Elliott-Wellen und Chartmuster, jeweils mit der bisherigen Trefferquote. */
@Component({
  selector: 'ks-forecast-page',
  imports: [MarketTabs, MatButtonModule, MatIconModule, MatProgressBarModule, PatternTable, PriceOutlook, RouterLink, WaveCount],
  templateUrl: './forecast-page.html',
  styleUrl: './forecast-page.scss',
})
export class ForecastPage implements OnInit {
  private readonly forecast = inject(ForecastApi);
  private readonly bitcoin = inject(BitcoinApi);

  protected readonly view = signal<ForecastView | null>(null);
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
