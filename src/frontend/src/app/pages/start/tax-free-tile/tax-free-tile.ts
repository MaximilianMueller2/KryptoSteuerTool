import { DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Holding } from '../../../core/api/models';
import { formatNumber } from '../../../core/charts/scales';
import { HoldingGroup } from '../../wealth/holdings-table/holding-groups';
import { Tile } from '../tile/tile';
import { detailsOf, taxFree } from './tax-free';

/** Wie viel vom Krypto-Bestand schon steuerfrei verkaufbar ist, insgesamt und je Coin, und was als Nächstes dazukommt. */
@Component({ selector: 'ks-tax-free-tile', imports: [DatePipe, RouterLink, Tile], templateUrl: './tax-free-tile.html', styleUrl: './tax-free-tile.scss' })
export class TaxFreeTile {
  readonly holdings = input.required<Holding[]>();
  readonly prices = input<Record<string, number> | null>(null);

  protected readonly round = (n: number) => formatNumber(n);
  /** Bis zu so vielen Coins ist Platz für Einzelheiten; sonst bliebe die Karte halb leer. */
  protected readonly few = 2;
  protected readonly detailsOf = (g: HoldingGroup) => detailsOf(g, Date.now());
  protected readonly free = computed(() => taxFree(this.holdings(), this.prices(), Date.now()));
}
