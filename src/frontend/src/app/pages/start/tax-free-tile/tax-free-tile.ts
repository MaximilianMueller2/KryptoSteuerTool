import { DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Holding } from '../../../core/api/models';
import { formatNumber } from '../../../core/charts/scales';
import { Tile } from '../tile/tile';
import { taxFree } from './tax-free';

/** Wie viel vom Krypto-Bestand schon steuerfrei verkaufbar ist, insgesamt und je Coin, und was als Nächstes dazukommt. */
@Component({ selector: 'ks-tax-free-tile', imports: [DatePipe, RouterLink, Tile], templateUrl: './tax-free-tile.html', styleUrl: './tax-free-tile.scss' })
export class TaxFreeTile {
  readonly holdings = input.required<Holding[]>();
  readonly prices = input<Record<string, number> | null>(null);

  protected readonly round = (n: number) => formatNumber(n);
  protected readonly free = computed(() => taxFree(this.holdings(), this.prices(), Date.now()));
}
