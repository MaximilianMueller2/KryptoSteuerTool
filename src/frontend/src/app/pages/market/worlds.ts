import { AssetChange, LiveAsset, MarketAsset, MarketSignal, MarketView, MarketWorld, WorldId } from '../../core/api/market-api';
import { ChartLine } from '../../core/charts/time-chart/time-chart';
import { formatMonth, formatNumber } from '../../core/charts/scales';
import { ChartDef } from './market-charts';
import { daily, indexed } from './market-readings';

/** Name, Adresse und Erklärung eines Markts. `many` benennt, was darin steckt („3 von 5 Coins“); `list` überschreibt die Liste. */
export interface WorldDef { id: WorldId; title: string; icon: string; path: string; what: string; many: string; list: string }

export const WORLDS: WorldDef[] = [
  { id: 'bitcoin', title: 'Bitcoin', icon: 'currency_bitcoin', path: '/markt/krypto/lage', what: 'Die größte Kryptowährung. Ihr Kurs zieht fast alle anderen mit.', many: '', list: '' },
  { id: 'og', title: 'OG-Coins', icon: 'history_edu', path: '/markt/krypto/lage/og-coins', what: 'Die ersten Coins, die sich nach Bitcoin durchgesetzt haben, allen voran Ethereum. Alle gibt es seit 2017 oder länger.', many: 'Coins', list: 'Die einzelnen Coins' },
  { id: 'alts', title: 'Altcoins', icon: 'scatter_plot', path: '/markt/krypto/lage/altcoins', what: 'Die neueren großen Coins wie Solana und BNB, zusammengefasst. Chancen und Risiken sind hier am größten.', many: 'Coins', list: 'Die einzelnen Coins' },
  { id: 'stocks', title: 'Aktien', icon: 'apartment', path: '/markt/aktien/lage', what: '24 Aktienmärkte weltweit, gemessen in Euro und mit Ausschüttungen.', many: 'Märkten', list: 'Alle Märkte im Einzelnen' },
  { id: 'commodities', title: 'Rohstoffe', icon: 'diamond', path: '/markt/rohstoffe/lage', what: '14 Rohstoffe von Gold bis Kakao, gemessen in Euro.', many: 'Rohstoffen', list: 'Alle Rohstoffe im Einzelnen' },
];

export const worldDef = (id: WorldId): WorldDef => WORLDS.find((w) => w.id === id)!;

/** „+5,1 %“; `null` ohne Wert. */
export const signedPercent = (v: number | null): string | null => (v === null ? null : `${v > 0 ? '+' : v < 0 ? '−' : ''}${formatNumber(Math.abs(v), 1)} %`);

/** Kurs mit seiner Einheit: „3.369 € je Feinunze“, „7.386 Punkte“. */
export function priceText(price: number, unit: string, currency = 'EUR'): string {
  if (unit === 'Punkte') return `${formatNumber(price)} Punkte`;
  return `${formatNumber(price, price >= 1000 ? 0 : 2)} ${currency === 'EUR' ? '€' : '$'} je ${unit}`;
}

/** Laufender Kurs, sonst der letzte Tages- oder Monatswert; `null`, wenn die App keinen Preis kennt. */
export function currentPrice(asset: MarketAsset, live: LiveAsset | undefined): string | null {
  if (live?.price && live.unit) return priceText(live.price, live.unit);
  return asset.price && asset.unit ? priceText(asset.price, asset.unit, asset.currency) : null;
}

/** Von wann ein Wert ist; Monatswerte tragen nur den Monat. */
export const standOf = (a: MarketAsset): string => (a.monthly ? `Mittel im ${formatMonth(a.day)}` : `Schlusskurs vom ${a.day.split('-').reverse().join('.')}`);

/** Woran man den Markt gerade erkennt, in einem Satz. */
export function headline(world: MarketWorld): string {
  const { many } = worldDef(world.id);
  // Bei Rohstoffen mit Monatswerten zählen zehn Monate statt 200 Tage.
  const average = world.id === 'commodities' ? 'langfristigen Schnitt' : '200-Tage-Schnitt';
  if (!world.index && !world.assets.length) return 'Dazu fehlen gerade Daten.';
  if (!world.assets.length) return world.index!.average < 0 ? `${formatNumber(-world.index!.average, 0)} % unter dem Schnitt der letzten 200 Tage` : `${formatNumber(world.index!.average, 0)} % über dem Schnitt der letzten 200 Tage`;
  const up = world.assets.filter((a) => a.average > 0).length;
  const all = world.assets.length;
  if (all === 1) return `${up ? 'Über' : 'Unter'} dem ${average}`;
  return up === 0 ? `Alle ${all} unter dem ${average}` : up === all ? `Alle ${all} über dem ${average}` : `${up} von ${all} ${many} über dem ${average}`;
}

/** Umfeld, das bei Aktien und Rohstoffen dazugehört. Fehlt davon etwas, weil eine Quelle nicht antwortet, soll das niemand übersehen. */
const AROUND: Partial<Record<WorldId, Record<string, string>>> = {
  stocks: { vix: 'VIX', rates: 'Zinsen', real: 'Realzins', 'cycle-us': 'US-Konjunktur', recession: 'Rezessionsrisiko' },
  commodities: { dollar: 'Dollar', real: 'Realzins', 'cycle-us': 'US-Konjunktur' },
};

/** Namen der Teile, die gerade fehlen. */
export const gaps = (world: MarketWorld): string[] => [...world.missing, ...Object.entries(AROUND[world.id] ?? {}).filter(([id]) => !world.signals.some((s) => s.id === id)).map(([, name]) => name)];

export type Period = keyof AssetChange;
export const PERIODS: { id: Period; label: string }[] = [{ id: 'month', label: '30 Tage' }, { id: 'quarter', label: '90 Tage' }, { id: 'year', label: '1 Jahr' }];
export interface Bar { id: string; name: string; path: string; query: { wert: string } | null; value: number }

/** Stellvertreter ihrer Märkte im Vergleich; alle Länder und Rohstoffe stehen in ihrer eigenen Marktlage. */
const COMPARED = ['bitcoin', 'og', 'alts', 'world', 'us', 'germany', 'gold', 'oil', 'goods'];

/** Krypto, Aktien und Rohstoffe nebeneinander, die besten zuerst, alles in Euro. */
export function ranking(worlds: MarketWorld[], period: Period): Bar[] {
  const rows = worlds.flatMap((w) => [w.index, ...w.assets].filter((a): a is MarketAsset => !!a && COMPARED.includes(a.id)).map((a) => ({
    id: a.id, name: a.name, path: worldDef(w.id).path, query: w.id === 'stocks' || w.id === 'commodities' ? { wert: a.id } : null, value: (a.euro ?? a)[period],
  })));
  return rows.filter((r): r is Bar => r.value !== null).sort((a, b) => b.value - a.value);
}

/** Aussagen ohne Wertung, die einen Markt nur einordnen; das Backend führt sie bei Bitcoin. */
export const contextOf = (id: WorldId, view: MarketView): MarketSignal[] => (id === 'alts' ? view.signals.filter((s) => s.area === 'altcoins') : []);

const COLORS: Partial<Record<WorldId, string>> = { og: 'var(--ks-c1)', alts: 'var(--ks-c2)' };

/** Verlauf von OG-Coins oder Altcoins im Vergleich zu Bitcoin, jede Linie vor einem Jahr auf 100 gesetzt. */
export function chartOf(world: MarketWorld, view: MarketView): ChartDef {
  const shown = [world.index, view.worlds.find((w) => w.id === 'bitcoin')?.index];
  const lines = (): ChartLine[] => {
    const values = shown.filter((a) => a?.series).map((a) => ({ a: a!, values: daily(view.series[a!.series!]) }));
    const base = Math.max(0, ...values.map((v) => v.values.length)) - 1 - 365;
    return values.map(({ a, values: v }) => ({ name: a.name, color: a.id === 'bitcoin' ? 'var(--ks-price)' : COLORS[world.id]!, values: indexed(v, base) }));
  };
  return {
    id: world.id, area: 'stocks', heading: 'Verlauf im Vergleich', source: 'altcoins', format: (v) => formatNumber(v, 1), days: 365, from: '2019-07-01',
    guides: [{ name: 'vor einem Jahr', value: 100 }], cycles: false, lines, help: 'Jede Linie stand vor einem Jahr bei 100. 120 heißt: 20 % gestiegen. Alles in US-Dollar.',
  };
}
