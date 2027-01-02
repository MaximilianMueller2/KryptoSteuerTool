import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LiveAsset, MarketAsset } from '../../../core/api/market-api';
import { formatMonth } from '../../../core/charts/scales';
import { DETAIL_VIEW, PERIODS, Period, currentPrice, signedPercent, standOf } from '../worlds';

/** Ab dieser Veränderung in Prozent ist eine Kachel voll eingefärbt. */
const FULL: Record<Period, number> = { month: 8, quarter: 15, year: 30 };

/** Landkarte: je Wert eine Kachel, nach Gruppen geordnet und nach der Entwicklung eingefärbt. Antippen zeigt ihn im Einzelnen. */
@Component({
  selector: 'ks-asset-map',
  imports: [RouterLink],
  templateUrl: './asset-map.html',
  styleUrl: './asset-map.scss',
})
export class AssetMap {
  readonly assets = input.required<MarketAsset[]>();
  readonly live = input<ReadonlyMap<string, LiveAsset>>(new Map());
  readonly heading = input.required<string>();

  protected readonly view = DETAIL_VIEW;
  protected readonly periods = PERIODS;
  protected readonly period = signal<Period>('month');
  protected readonly full = computed(() => FULL[this.period()]);
  protected readonly groups = computed(() => {
    const groups = new Map<string, MarketAsset[]>();
    for (const a of this.assets()) groups.set(a.group ?? '', [...(groups.get(a.group ?? '') ?? []), a]);
    return [...groups].map(([name, assets]) => ({ name, tiles: assets.map((a) => this.tile(a)) }));
  });

  private tile(a: MarketAsset) {
    const value = a[this.period()];
    // Schon eine kleine Bewegung soll man sehen, eine Null bleibt grau.
    const strength = value ? 12 + Math.min(1, Math.abs(value) / this.full()) * 30 : 0;
    // Trennstelle für schmale Kacheln: Der Browser kennt nicht überall deutsche Silben.
    return { id: a.id, name: a.name.replace('Schwellenl', 'Schwellen\u00adl'), value: signedPercent(value) ?? 'keine Angabe', css: !value ? '' : value > 0 ? 'up' : 'down', strength: `${strength.toFixed(0)}%`, price: currentPrice(a, this.live().get(a.id)), until: a.monthly ? formatMonth(a.day).split(' ')[0] : null, asOf: standOf(a) };
  }
}
