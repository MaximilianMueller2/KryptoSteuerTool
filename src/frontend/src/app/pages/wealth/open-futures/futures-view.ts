import { FuturesAccount } from '../../../core/api/wealth-api';

/** „BTCUSDT“ wird zu „BTC/USDT“; was sich nicht eindeutig trennen lässt, bleibt, wie die Börse es nennt. */
export function marketName(market: string, coin: string): string {
  const base = market.toUpperCase().endsWith(coin.toUpperCase()) ? market.slice(0, -coin.length).replace(/[-_/]$/, '') : '';
  return base ? `${base}/${coin}` : market;
}

/** Summen über alle Positionen; `null`, sobald eine davon keinen Wert in Euro hat, denn eine Teilsumme sähe vollständig aus. */
export function totalsOf(accounts: FuturesAccount[]): { marginEur: number | null; resultEur: number | null } {
  const positions = accounts.flatMap((a) => a.positions ?? []);
  const sum = (values: (number | null)[]) => (values.length === 0 || values.includes(null) ? null : values.reduce<number>((s, v) => s + v!, 0));
  return { marginEur: sum(positions.map((p) => p.marginEur)), resultEur: sum(positions.map((p) => p.resultEur)) };
}
