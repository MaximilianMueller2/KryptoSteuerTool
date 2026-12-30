import { BuyView, ForecastView, OutlookDip } from '../../../core/api/forecast-api';
import { Amounts, usdAmounts } from '../forecast-readings';

/** Was die günstigen Zonen eines Coins, Aktienmarkts oder Rohstoffs brauchen. */
export interface BuyModel {
  name: string; price: number; buy: BuyView; amounts: Amounts;
  /** Nächstes erwartetes Hoch; gibt es nur mit Vierjahreszyklus. */
  high: { p50: number; middle: string } | null;
  /** Tiefste Kurse bis dahin, die mit 50, 25 und 10 % Chance erreicht werden, und wie oft das früher eintrat. */
  lows: { days: number; prices: number[] }[]; hits: number[] | null;
  /** Woran die Aussage krankt. */
  limits: string;
}

export function coinBuy({ coin, outlook, buy }: ForecastView): BuyModel {
  const rows = outlook.dips.filter((d) => d.checks > 0);
  /** Über alle Zeiträume gemittelt. */
  const mean = (pick: (d: OutlookDip) => number) => rows.reduce((sum, d) => sum + pick(d), 0) / rows.length;
  return {
    name: coin.name, price: outlook.price, buy: buy!, amounts: usdAmounts(outlook.price), high: outlook.cycle?.next.find((s) => s.isTop) ?? null,
    lows: outlook.dips.map((d) => ({ days: d.days, prices: [d.half, d.quarter, d.tenth] })), hits: rows.length ? [mean((d) => d.hitHalf), mean((d) => d.hitQuarter), mean((d) => d.hitTenth)] : null,
    limits: 'Es gab nur wenige solcher Phasen, und untersucht sind nur Coins, die es heute noch gibt. Das ist eine Orientierung, keine Anlageempfehlung.',
  };
}
