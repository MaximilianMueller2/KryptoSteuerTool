import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MarketView } from '../../../core/api/market-api';
import { formatNumber, formatPercent } from '../../../core/charts/scales';

const NAMES: Record<number, string> = { 10000: 'Größte Wale, Börsen, Fonds', 1000: 'Wale', 100: 'Große Anleger', 10: 'Wohlhabende', 1: 'Mittlere Anleger', 0.1: 'Kleinanleger', 0.01: 'Kleine Beträge', 0: 'Kleinstbeträge' };
const amount = (v: number) => v.toLocaleString('de-DE');
const signed = (v: number, text: (v: number) => string) => (v === 0 ? '±0' : `${v > 0 ? '+' : '−'}${text(Math.abs(v))}`);

/** Wie viele Bitcoin-Adressen wie viel halten, von den Walen bis zu Kleinstbeträgen. */
@Component({
  selector: 'ks-holders',
  imports: [MatIconModule],
  templateUrl: './holders.html',
  styleUrl: './holders.scss',
})
export class Holders {
  readonly view = input.required<MarketView>();

  private readonly total = computed(() => this.view().holders.reduce((s, h) => s + (h.bitcoin ?? 0), 0));
  private readonly most = computed(() => Math.max(...this.view().holders.map((h) => h.bitcoin ?? 0)));
  protected readonly rows = computed(() => this.view().holders.map((h) => {
    const share = h.bitcoin === null ? null : (h.bitcoin / this.total()) * 100;
    const flow = h.bitcoin === null || !h.bitcoinBefore ? null : (h.bitcoin / h.bitcoinBefore - 1) * 100;
    return {
      from: h.from, range: h.to === null ? `mehr als ${amount(h.from)} BTC` : h.from === 0 ? `weniger als ${amount(h.to)} BTC` : `${amount(h.from)} bis ${amount(h.to)} BTC`, name: NAMES[h.from] ?? '',
      addresses: formatNumber(h.addresses), change: signed(h.addresses - h.addressesBefore, formatNumber), share, shareText: share === null ? '–' : formatPercent(share), width: ((h.bitcoin ?? 0) / this.most()) * 100,
      flow: flow === null ? '' : Math.abs(flow) < 0.05 ? 'unverändert' : signed(flow, formatPercent), up: (flow ?? 0) >= 0.05, down: (flow ?? 0) <= -0.05,
    };
  }));
  protected readonly reading = computed(() => {
    const holders = this.view().holders;
    const all = holders.reduce((s, h) => s + h.addresses, 0);
    const small = holders.filter((h) => h.to !== null && h.to <= 1).reduce((s, h) => s + h.addresses, 0);
    const top = holders[0];
    return `${formatNumber(top.addresses)} Adressen halten jeweils mehr als ${amount(top.from)} Bitcoin, zusammen ${formatPercent(((top.bitcoin ?? 0) / this.total()) * 100, 0)} aller Coins. ${formatPercent((small / all) * 100)} aller Adressen halten weniger als 1 Bitcoin.`;
  });
  protected readonly source = computed(() => this.view().sources.find((s) => s.id === 'btc-addresses'));
}
