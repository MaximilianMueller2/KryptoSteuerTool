import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { BitcoinApi, LiquidationView } from '../../../core/api/bitcoin-api';
import { formatPercent, formatUsd, formatUsdShort } from '../../../core/charts/scales';
import { ChartCard } from '../chart-card/chart-card';
import { liquidationReading } from '../bitcoin-readings';

/** Gezeigter Abstand zum Kurs in Prozent; weiter weg liegt bei üblichen Hebeln fast nichts. */
const REACH = 15;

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
  protected readonly source = { provider: 'OKX (offene Futures), eigene Schätzung', website: 'https://www.okx.com/' };

  protected readonly reading = computed(() => (this.data() ? liquidationReading(this.data()!) : ''));
  protected readonly price = computed(() => formatUsd(this.data()?.price ?? 0));
  private readonly near = computed(() => {
    const d = this.data();
    return d ? d.levels.map((l) => ({ ...l, away: ((l.from + l.to) / 2 / d.price - 1) * 100 })).filter((l) => Math.abs(l.away) <= REACH).sort((a, b) => b.from - a.from) : [];
  });
  /** Zusammengefasst in Schritten von einem Prozent, von hohen zu niedrigen Kursen wie auf einer Kursachse. Fett: die größten je Seite. */
  protected readonly steps = computed(() => {
    const sums = { above: new Map<number, number>(), below: new Map<number, number>() };
    for (const l of this.near()) {
      const step = Math.min(REACH - 1, Math.floor(Math.abs(l.away)));
      if (l.shortUsd > 0) sums.above.set(step, (sums.above.get(step) ?? 0) + l.shortUsd);
      if (l.longUsd > 0) sums.below.set(step, (sums.below.get(step) ?? 0) + l.longUsd);
    }
    const max = Math.max(1, ...sums.above.values(), ...sums.below.values());
    const side = (values: Map<number, number>, sign: 1 | -1) => {
      const third = [...values.values()].sort((a, b) => b - a)[Math.min(2, values.size - 1)] ?? 0;
      return [...values].sort(([a], [b]) => (b - a) * sign).map(([step, usd]) => ({
        price: about(this.data()!.price * (1 + (sign * (step + 0.5)) / 100)), away: `${sign > 0 ? '+' : '−'}${step}–${step + 1} %`, usd: formatUsdShort(usd), width: (usd / max) * 100, top: usd >= third,
      }));
    };
    return { above: side(sums.above, 1), below: side(sums.below, -1) };
  });
  /** Jede geschätzte Stufe einzeln. */
  protected readonly rows = computed(() => this.near().flatMap((l) => ([['short', l.shortUsd], ['long', l.longUsd]] as const).filter(([, usd]) => usd > 0).map(([side, usd]) => ({
    key: side + l.from, price: about((l.from + l.to) / 2), away: `${l.away > 0 ? '+' : '−'}${formatPercent(Math.abs(l.away))}`, usd: formatUsdShort(usd),
  }))));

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
