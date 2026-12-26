import { Component, computed, input } from '@angular/core';
import { MarketView } from '../../../core/api/market-api';
import { formatNumber, formatPercent } from '../../../core/charts/scales';

/** Unternehmen mit den größten Bitcoin-Beständen. */
@Component({ selector: 'ks-treasuries', templateUrl: './treasuries.html', styleUrl: './treasuries.scss' })
export class Treasuries {
  readonly view = input.required<MarketView>();

  protected readonly source = computed(() => this.view().sources.find((s) => s.id === 'treasuries-btc'));
  protected readonly rows = computed(() => {
    const list = this.view().treasuries;
    return (list?.holders ?? []).map((h) => ({ name: h.name, bitcoin: formatNumber(h.bitcoin), share: formatPercent((h.bitcoin / list!.total) * 100), width: (h.bitcoin / list!.holders[0].bitcoin) * 100 }));
  });
  protected readonly total = computed(() => formatNumber(this.view().treasuries?.total ?? 0));
}
