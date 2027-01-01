import { Component, computed, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { formatNumber, formatPercent, formatUsd } from '../../../core/charts/scales';
import { gaugeLabel, lastPrice } from '../bitcoin-readings';

/** Der laufende Kurs und die Gesamtlage im Zyklus. */
@Component({
  selector: 'ks-key-figures',
  imports: [LiveBadge],
  templateUrl: './key-figures.html',
  styleUrl: './key-figures.scss',
})
export class KeyFigures {
  readonly view = input.required<BitcoinView>();

  protected readonly price = computed(() => {
    const v = this.view();
    const change = v.price?.change24h ?? null;
    return {
      usd: formatUsd(lastPrice(v)),
      eur: v.price?.eur ? `${formatNumber(v.price.eur)} €` : null,
      change: change === null ? null : { up: change >= 0, text: `${change >= 0 ? '+' : '−'}${formatPercent(Math.abs(change))}` },
    };
  });
  protected readonly gauge = computed(() => {
    const g = this.view().gauge;
    return g ? { value: Math.round(g.value), label: gaugeLabel(g.value) } : null;
  });
}
