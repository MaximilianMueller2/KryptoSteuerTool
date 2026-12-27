import { Component, computed, input, linkedSignal } from '@angular/core';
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
      change: change === null ? null : { up: change >= 0, text: `${change >= 0 ? '▲ +' : '▼ −'}${formatPercent(Math.abs(change))}` },
    };
  });
  /** Richtung der letzten Kursbewegung, der Betrag leuchtet dabei kurz auf. */
  private readonly change = linkedSignal<number, { price: number; move: number }>({
    source: () => lastPrice(this.view()),
    computation: (price, before) => ({ price, move: before ? Math.sign(price - before.value.price) : 0 }),
  });
  protected readonly move = computed(() => this.change().move);
  protected readonly gauge = computed(() => {
    const g = this.view().gauge;
    return g ? { value: Math.round(g.value), label: gaugeLabel(g.value) } : null;
  });
}
