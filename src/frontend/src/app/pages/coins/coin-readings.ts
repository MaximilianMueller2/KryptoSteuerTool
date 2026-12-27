import { CoinAspect, CoinCard, CoinFacts, CoinGroup, CoinRating } from '../../core/api/coins-api';
import { WealthView } from '../../core/api/wealth-api';
import { formatEur, formatNumber } from '../../core/charts/scales';

/** `scale`: was die niedrigste und die höchste Stufe bedeuten. */
export interface AspectInfo { id: CoinAspect; label: string; icon: string; question: string; scale: [string, string] }

/** Was die Steckbriefe einstufen, in fester Reihenfolge; der ganze Maßstab steht in docs/15-coins.md. */
export const ASPECTS: AspectInfo[] = [
  { id: 'Use', label: 'Nutzung', icon: 'groups', question: 'Wird der Coin wirklich gebraucht?', scale: ['wird fast nur gehandelt', 'täglich von sehr vielen genutzt'] },
  { id: 'Economy', label: 'Wirtschaft', icon: 'payments', question: 'Verdient das Projekt Geld, und haben Halter etwas davon?', scale: ['kaum Einnahmen, viele neue Coins', 'hohe Einnahmen, die Haltern zugutekommen'] },
  { id: 'Speed', label: 'Tempo', icon: 'bolt', question: 'Wie schnell ist eine Zahlung endgültig?', scale: ['bis zu einer Stunde', 'rund eine Sekunde oder schneller'] },
  { id: 'Security', label: 'Sicherheit', icon: 'shield', question: 'Wie schwer ist das Netz anzugreifen, und wie wenig hängt es an Einzelnen?', scale: ['hängt an einem einzigen Betreiber', 'sehr viele unabhängige Betreiber, lange bewährt'] },
  { id: 'Uptime', label: 'Stabilität', icon: 'cloud_done', question: 'Läuft das Netz ohne Ausfälle?', scale: ['mehrere Ausfälle im letzten Jahr', 'seit Jahren kein Stillstand bekannt'] },
  { id: 'Quantum', label: 'Quantenschutz', icon: 'encrypted', question: 'Hält der Coin künftigen Quantencomputern stand?', scale: ['kein beschlossener Plan', 'von Anfang an quantensicher'] },
  { id: 'Established', label: 'Etabliert', icon: 'workspace_premium', question: 'Wie lange und wie breit hat er sich schon durchgesetzt?', scale: ['jung oder sehr klein', 'seit Jahren unter den größten'] },
];

export const GROUPS: { id: CoinGroup; label: string; plural: string }[] = [
  { id: 'Money', label: 'Digitales Geld', plural: 'Digitales Geld' },
  { id: 'Platform', label: 'Plattform für Apps', plural: 'Plattformen für Apps' },
  { id: 'Finance', label: 'Finanz-App', plural: 'Finanz-Apps' },
  { id: 'Infrastructure', label: 'Daten, KI & Rechenleistung', plural: 'Daten, KI & Rechenleistung' },
  { id: 'Meme', label: 'Spaß-Coin', plural: 'Spaß-Coins' },
  { id: 'Stable', label: 'Stablecoin', plural: 'Stablecoins' },
];

const WORDS = ['schwach', 'eher schwach', 'mittel', 'stark', 'sehr stark'];
/** Einstufung in Worten; `null` heißt, dass eine belastbare Quelle fehlt. */
export const scoreWord = (value: number | null): string => (value === null ? 'offen' : WORDS[value - 1]);

/** Urgesteine starteten bis 2017, Newcomer ab 2023. */
export const ageOf = (since: number): 'old' | 'new' | null => (since <= 2017 ? 'old' : since >= 2023 ? 'new' : null);

/** Mittlere Einstufung in den gewünschten Punkten. Unbekanntes zählt wie schwach, damit Ungeprüftes nicht nach vorn rückt. */
export function match(coin: { scores: CoinRating[] }, wanted: readonly CoinAspect[]): number | null {
  if (wanted.length === 0) return null;
  return wanted.reduce((sum, id) => sum + (coin.scores.find((s) => s.aspect === id)?.value ?? 1), 0) / wanted.length;
}

const small = new Intl.NumberFormat('de-DE', { maximumSignificantDigits: 3 });
const compact = new Intl.NumberFormat('de-DE', { notation: 'compact', maximumSignificantDigits: 3 });

export const priceText = (v: number): string => (v >= 1 ? formatEur(v) : `${small.format(v)}\u00a0€`);
export const percentText = (v: number): string => `${v < 0 ? '−' : '+'}${formatNumber(Math.abs(v), Math.abs(v) >= 10 ? 0 : 1)}\u00a0%`;
/** Große Zahlen kurz, z. B. „934 Mrd.“. */
export const bigText = (v: number): string => compact.format(v);

/** Wie viel der Menge schon im Umlauf ist; ohne Angaben `null`. */
export function supplyReading(f: CoinFacts): { share: number | null; text: string } | null {
  if (f.circulating === null) return null;
  const all = f.maxSupply ?? f.totalSupply;
  // Ohne Grenze und ohne gesperrte Coins sagt ein Anteil nichts.
  const share = all === null || (f.maxSupply === null && f.circulating >= all * 0.995) ? null : Math.min(1, f.circulating / all);
  return { share, text: f.maxSupply === null ? 'Keine feste Obergrenze.' : `Mehr als ${bigText(f.maxSupply)} wird es nie geben.` };
}

/** Eigene Coins mit ihrem Wert, größter zuerst. Frühere Kürzel stehen unter dem heutigen. `null`: Wert unbekannt. */
export function holdings(view: WealthView, cards: readonly CoinCard[]): Map<string, number | null> {
  const current = new Map(cards.flatMap((c) => c.aliases.map((a) => [a, c.symbol] as const)));
  const held = new Map<string, number | null>();
  for (const g of view.groups)
    for (const p of g.positions) {
      const symbol = p.coin ?? (g.class === 'Crypto' ? p.symbol : null);
      if (!symbol || !p.quantity || p.quantity <= 0) continue;
      const key = current.get(symbol) ?? symbol;
      const before = held.get(key);
      held.set(key, before == null ? p.valueEur : before + (p.valueEur ?? 0));
    }
  return held;
}
