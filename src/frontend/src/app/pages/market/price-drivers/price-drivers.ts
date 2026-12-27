import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { OutlookModel } from '../../../core/api/forecast-api';
import { formatNumber } from '../../../core/charts/scales';
import { DRIVERS, driverState } from '../forecast-readings';
import { MarketPush } from '../market-push/market-push';

/** Ab dieser Verschiebung lohnt sich ein Balken. */
const NOTABLE = 0.005;

const signed = (share: number): string => Math.abs(share) < 0.0005 ? '0\u00a0%' : `${share > 0 ? '+' : '−'}${formatNumber(Math.abs(share) * 100, Math.abs(share) < 0.1 ? 1 : 0)}\u00a0%`;

/** Welche Einflüsse die Mitte der Prognose nach oben oder unten schieben; sie stecken schon in den Spannen. */
@Component({
  selector: 'ks-price-drivers',
  imports: [MarketPush, MatIconModule],
  templateUrl: './price-drivers.html',
  styleUrl: './price-drivers.scss',
})
export class PriceDrivers {
  readonly model = input.required<OutlookModel>();
  /** Einzelne Marktkennzahlen gibt es nur für Bitcoin. */
  readonly details = input(true);

  private readonly all = computed(() => {
    const { drivers, horizons } = this.model();
    const at = (days: number) => horizons.findIndex((h) => h.days === days);
    const [near, year] = [at(90), at(365)];
    return drivers.map((d) => ({ ...DRIVERS[d.id], id: d.id, state: driverState(d.score), near: d.push[near] ?? 0, year: d.push[year] ?? 0 }));
  });
  protected readonly rows = computed(() => {
    const shown = this.all().filter((d) => Math.max(Math.abs(d.near), Math.abs(d.year)) >= NOTABLE).sort((a, b) => b.year - a.year);
    const max = Math.max(...shown.map((d) => Math.abs(d.year)), 0.02);
    return shown.map((d) => ({ ...d, up: d.year >= 0, width: (Math.abs(d.year) / max) * 50, yearText: signed(d.year), nearText: signed(d.near) }));
  });
  protected readonly quiet = computed(() => this.all().filter((d) => !this.rows().some((r) => r.id === d.id)).map((d) => ({ id: d.id, text: `${d.name}${d.state ? ` (${d.state.name})` : ''}` })));
}
