import { Component, computed, input, linkedSignal } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { daysBetween, formatDay, formatNumber, formatPercent, formatUsd } from '../../../core/charts/scales';
import { allTimeHigh, fearLabel, gaugeLabel, lastIndex, lastPrice, rainbowBand, strengthLabel, today } from '../bitcoin-readings';

/** Die wichtigsten Zahlen auf einen Blick; jede Kachel führt zu ihrem Schaubild. */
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
  protected readonly tiles = computed(() => {
    const v = this.view();
    const ath = allTimeHigh(v);
    const fear = v.fearGreed[v.fearGreed.length - 1];
    const rate = v.fedRate[v.fedRate.length - 1];
    const strength = v.lines.strength[lastIndex(v)];
    const band = rainbowBand(v, lastIndex(v));
    const halving = v.halvings[v.halvings.length - 1];
    const tiles = [
      { label: 'Abstand zum Allzeithoch', value: ath.drop > -0.05 ? 'Am Hoch' : `−${formatPercent(Math.abs(ath.drop))}`, note: `${formatUsd(ath.price)} am ${formatDay(ath.index === lastIndex(v) ? today(v) : this.day(ath.index))}` },
      { label: 'Tage seit dem Halving', value: formatNumber(daysBetween(halving, today(v))), note: `nächstes etwa ${v.theory.nextHalving.slice(0, 4)}` },
    ];
    if (strength !== null && strength !== undefined) tiles.push({ label: 'Marktphase', value: strengthLabel(strength), note: 'Kurs zu 155-Tage-Schnitt' });
    if (band) tiles.push({ label: 'Rainbow Chart', value: band, note: 'Bewertungsband' });
    if (fear) tiles.push({ label: 'Fear & Greed', value: formatNumber(fear.value), note: `${fearLabel(fear.value)} · ${formatDay(fear.day)}` });
    if (rate) tiles.push({ label: 'US-Leitzins', value: formatPercent(rate.value, 2), note: 'obere Grenze des Zielbands' });
    return tiles;
  });

  private day(index: number): string {
    return new Date(Date.parse(this.view().start!) + index * 86_400_000).toISOString().slice(0, 10);
  }
}
