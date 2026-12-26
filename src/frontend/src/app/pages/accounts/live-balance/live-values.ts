import { Balances } from '../../../core/api/models';
import { LivePrices } from '../../../core/live/live-prices';

/** Rechnet Kontostände und Kursliste mit den neuesten Kursen nach; Coins ohne neuen Kurs behalten ihren Stand. */
export function withLive(b: Balances, live: LivePrices | null): Balances {
  if (!live?.atUtc) return b;
  return {
    pricesAtUtc: live.atUtc,
    eurPrices: { ...b.eurPrices, ...live.eurPrices },
    accounts: b.accounts.map((a) => {
      if (a.error) return a;
      const items = a.items.map((i) => {
        const price = live.eurPrices[i.asset];
        return price === undefined ? i : { ...i, eurPrice: price, eurValue: i.amount * price };
      });
      const valued = items.filter((i) => i.eurValue !== null);
      return { ...a, items, totalEur: items.length === 0 ? 0 : valued.length === 0 ? null : valued.reduce((s, i) => s + i.eurValue!, 0), withoutPrice: items.filter((i) => i.eurValue === null).map((i) => i.asset) };
    }),
  };
}
