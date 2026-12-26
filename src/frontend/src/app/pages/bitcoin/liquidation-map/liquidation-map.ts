import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { BitcoinApi, LiquidationView } from '../../../core/api/bitcoin-api';
import { formatPercent, formatUsd, formatUsdShort } from '../../../core/charts/scales';
import { ChartCard } from '../chart-card/chart-card';
import { liquidationReading } from '../bitcoin-readings';

/** Gezeigter Abstand zum Kurs; weiter weg liegt bei üblichen Hebeln fast nichts. */
const REACH = 0.15;

/** Geschätzte Schwellen stehen gerundet da, damit sie nicht genauer wirken, als sie sind. */
const about = (price: number): string => formatUsd(price >= 1000 ? Math.round(price / 10) * 10 : price);

@Component({
  selector: 'ks-liquidation-map',
  imports: [ChartCard, MatButtonModule],
  templateUrl: './liquidation-map.html',
  styleUrl: './liquidation-map.scss',
})
export class LiquidationMap implements OnInit {
  private readonly api = inject(BitcoinApi);
  protected readonly data = signal<LiquidationView | null>(null);
  protected readonly state = signal<'loading' | 'ready' | 'empty' | 'error'>('loading');
  protected readonly source = { provider: 'Binance Futures (offenes Interesse), eigene Schätzung', website: 'https://www.binance.com/' };

  protected readonly reading = computed(() => (this.data() ? liquidationReading(this.data()!) : ''));
  protected readonly price = computed(() => formatUsd(this.data()?.price ?? 0));
  /** Von hohen zu niedrigen Kursen, wie auf einer Kursachse. */
  protected readonly rows = computed(() => {
    const d = this.data();
    if (!d) return { above: [], below: [] };
    const near = d.levels.filter((l) => Math.abs((l.from + l.to) / 2 / d.price - 1) <= REACH);
    const max = Math.max(1, ...near.map((l) => Math.max(l.longUsd, l.shortUsd)));
    const side = (key: 'longUsd' | 'shortUsd') => near.filter((l) => l[key] > 0).sort((a, b) => b.from - a.from).map((l) => {
      const middle = (l.from + l.to) / 2;
      const away = (middle / d.price - 1) * 100;
      return { price: about(middle), away: `${away > 0 ? '+' : '−'}${formatPercent(Math.abs(away))}`, usd: formatUsdShort(l[key]), width: (l[key] / max) * 100 };
    });
    return { above: side('shortUsd'), below: side('longUsd') };
  });

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    this.api.liquidations().subscribe({
      next: (v) => {
        this.data.set(v);
        this.state.set(v && v.levels.length ? 'ready' : 'empty');
      },
      error: () => this.state.set('error'),
    });
  }
}
