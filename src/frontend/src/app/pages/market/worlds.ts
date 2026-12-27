import { MarketAsset, MarketSignal, MarketView, MarketWorld, WorldId } from '../../core/api/market-api';
import { ChartLine } from '../../core/charts/time-chart/time-chart';
import { formatNumber } from '../../core/charts/scales';
import { ChartDef } from './market-charts';
import { daily, indexed, verdict } from './market-readings';

/** Name, Adresse und Erklärung eines Markts. `many` benennt, was darin steckt („3 von 5 Coins“); `list` überschreibt die Liste. */
export interface WorldDef { id: WorldId; title: string; icon: string; path: string; what: string; many: string; list: string }

export const WORLDS: WorldDef[] = [
  { id: 'bitcoin', title: 'Bitcoin', icon: 'currency_bitcoin', path: '/markt/bitcoin', what: 'Die größte Kryptowährung. Ihr Kurs zieht fast alle anderen mit.', many: '', list: '' },
  { id: 'og', title: 'OG-Coins', icon: 'history_edu', path: '/markt/og-coins', what: 'Die ersten Coins, die sich nach Bitcoin durchgesetzt haben, allen voran Ethereum. Alle gibt es seit 2017 oder länger.', many: 'Coins', list: 'Die einzelnen Coins' },
  { id: 'alts', title: 'Altcoins', icon: 'scatter_plot', path: '/markt/altcoins', what: 'Die neueren großen Coins wie Solana und BNB, zusammengefasst. Chancen und Risiken sind hier am größten.', many: 'Coins', list: 'Die einzelnen Coins' },
  { id: 'stocks', title: 'Aktien', icon: 'apartment', path: '/markt/aktien', what: 'Der klassische Markt: Firmen weltweit, in den USA, in Europa und in Schwellenländern.', many: 'Märkten', list: 'Die einzelnen Märkte' },
  { id: 'commodities', title: 'Rohstoffe', icon: 'diamond', path: '/markt/rohstoffe', what: 'Gold, Silber, Öl und ein Korb aus vielen Rohstoffen.', many: 'Rohstoffen', list: 'Die einzelnen Rohstoffe' },
];

export const worldDef = (id: WorldId): WorldDef => WORLDS.find((w) => w.id === id)!;

/** „+5,1 %“; `null` ohne Wert. */
export const signedPercent = (v: number | null): string | null => (v === null ? null : `${v > 0 ? '+' : v < 0 ? '−' : ''}${formatNumber(Math.abs(v), 1)} %`);

/** Woran man den Markt gerade erkennt, in einem Satz. */
export function headline(world: MarketWorld): string {
  const { many } = worldDef(world.id);
  if (!world.index && !world.assets.length) return 'Dazu fehlen gerade Daten.';
  if (!world.assets.length) return world.index!.average < 0 ? `${formatNumber(-world.index!.average, 0)} % unter dem Schnitt der letzten 200 Tage` : `${formatNumber(world.index!.average, 0)} % über dem Schnitt der letzten 200 Tage`;
  const up = world.assets.filter((a) => a.average > 0).length;
  const all = world.assets.length;
  if (all === 1) return up ? 'Über dem 200-Tage-Schnitt' : 'Unter dem 200-Tage-Schnitt';
  return up === 0 ? `Alle ${all} unter dem 200-Tage-Schnitt` : up === all ? `Alle ${all} über dem 200-Tage-Schnitt` : `${up} von ${all} ${many} über dem 200-Tage-Schnitt`;
}

/** Was bei Aktien und Rohstoffen dazugehört. Fehlt davon etwas, weil eine Quelle nicht antwortet, soll das niemand übersehen. */
const PARTS: Partial<Record<WorldId, { assets: Record<string, string>; signals: Record<string, string> }>> = {
  stocks: { assets: { world: 'Aktien weltweit', us: 'USA', tech: 'US-Technologie', europe: 'Europa', germany: 'Deutschland', emerging: 'Schwellenländer' }, signals: { vix: 'VIX', rates: 'Zinsen', real: 'Realzins', 'cycle-us': 'US-Konjunktur', recession: 'Rezessionsrisiko' } },
  commodities: { assets: { gold: 'Gold', silver: 'Silber', oil: 'Öl', goods: 'Rohstoffe gesamt' }, signals: { dollar: 'Dollar', real: 'Realzins', 'cycle-us': 'US-Konjunktur' } },
};

/** Namen der Teile, die gerade fehlen. */
export function gaps(world: MarketWorld): string[] {
  const parts = PARTS[world.id];
  if (!parts) return [];
  const absent = (all: Record<string, string>, there: { id: string }[]) => Object.entries(all).filter(([id]) => !there.some((x) => x.id === id)).map(([, name]) => name);
  return [...absent(parts.assets, world.assets), ...absent(parts.signals, world.signals)];
}

/** Wo die Lage gut und wo sie schlecht ist, für den Satz ganz oben. */
export function balance(worlds: MarketWorld[]): { up: string[]; mixed: string[]; down: string[] } {
  const names = (tone: string) => worlds.filter((w) => w.score !== null && verdict(w.score).tone === tone).map((w) => worldDef(w.id).title);
  return { up: names('good'), mixed: names('neutral'), down: names('bad') };
}

export type Period = 'month' | 'quarter' | 'year';
export interface Bar { id: string; name: string; path: string; value: number }

/** Alle Märkte und Rohstoffe nebeneinander, die besten zuerst. Einzelne Coins stehen nur in ihrem Markt. */
export function ranking(worlds: MarketWorld[], period: Period): Bar[] {
  const rows = worlds.flatMap((w) => {
    const items: MarketAsset[] = w.id === 'stocks' || w.id === 'commodities' ? w.assets : w.index ? [w.index] : [];
    return items.map((a) => ({ id: a.id, name: a.name, path: worldDef(w.id).path, value: a[period] }));
  });
  return rows.filter((r): r is Bar => r.value !== null).sort((a, b) => b.value - a.value);
}

/** Aussagen ohne Wertung, die einen Markt nur einordnen; das Backend führt sie bei Bitcoin. */
export const contextOf = (id: WorldId, view: MarketView): MarketSignal[] => (id === 'alts' ? view.signals.filter((s) => s.area === 'altcoins') : []);

const COLORS: Record<string, string> = {
  bitcoin: 'var(--ks-price)', og: 'var(--ks-c1)', alts: 'var(--ks-c2)',
  world: 'var(--ks-price)', us: 'var(--ks-c1)', tech: 'var(--ks-c2)', europe: 'var(--ks-c3)', germany: 'var(--ks-c4)', emerging: 'var(--ks-c5)',
  goods: 'var(--ks-price)', gold: 'var(--ks-c5)', silver: 'var(--ks-c1)', oil: 'var(--ks-c2)',
};
const SOURCES: Record<WorldId, string> = { bitcoin: 'btc-onchain', og: 'altcoins', alts: 'altcoins', stocks: 'urth', commodities: 'iau' };

/** Verlauf eines Markts, jede Linie vor einem Jahr auf 100 gesetzt; Coins im Vergleich zu Bitcoin. */
export function chartOf(world: MarketWorld, view: MarketView): ChartDef {
  const bitcoin = view.worlds.find((w) => w.id === 'bitcoin')?.index;
  const shown = world.id === 'og' || world.id === 'alts' ? [world.index, bitcoin] : world.assets;
  const lines = (): ChartLine[] => {
    const values = shown.filter((a) => a?.series).map((a) => ({ a: a!, values: daily(view.series[a!.series!]) }));
    const base = Math.max(0, ...values.map((v) => v.values.length)) - 1 - 365;
    return values.map(({ a, values: v }) => ({ name: a.name, color: COLORS[a.id] ?? 'var(--ks-c3)', values: indexed(v, base) }));
  };
  return {
    id: world.id, area: 'stocks', heading: 'Verlauf im Vergleich', source: SOURCES[world.id], format: (v) => formatNumber(v, 1), days: 365, from: world.id === 'og' || world.id === 'alts' ? '2019-07-01' : '2006-07-10',
    guides: [{ name: 'vor einem Jahr', value: 100 }], cycles: false, lines, help: 'Jede Linie stand vor einem Jahr bei 100. 120 heißt: 20 % gestiegen. Bei Fonds ohne Ausschüttungen, alles in US-Dollar.',
  };
}
