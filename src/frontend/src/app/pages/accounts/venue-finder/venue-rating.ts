import { knownProvider } from '../account-catalog';
import { Feature, Fee, Home, Need, Offer, Purpose, Venue } from './venues';

export type Priority = 'balanced' | 'cost' | 'safety' | 'stress';
/** Antworten aus dem Finder. `amount`: üblicher Betrag je Kauf; `wallet`: Coins sollen sich auszahlen lassen; `needs`: Funktionen, die das Konto können muss. */
export interface Wishes { home: Home; purpose: Purpose; amount: number; priority: Priority; wallet: boolean; needs: Need[] }
/** 3 = gut, 2 = mittel, 1 = schwach, `null` = nicht belegt. */
export type Level = 1 | 2 | 3 | null;
export interface Criterion { id: 'cost' | 'safety' | 'stress' | 'tax' | 'app' | Need; label: string; level: Level; text: string; /** Wort statt „gut, mittel, schwach“. */ word?: string }
/** Gewünschte Funktion, die nicht nachgewiesen ist; `absent`: Der Anbieter hat sie belegt nicht. */
export interface Missing { id: Need; label: string; absent: boolean }
/** Gebühr je Auftrag; `open`: dazu kommt ein Aufschlag, dessen Höhe niemand nennt. */
export interface Cost { crypto: number | null; stocks: number | null; open: boolean }
export interface Ranked { venue: Venue; criteria: Criterion[]; cost: Cost; missing: Missing[]; /** Gewünschte Funktionen, die es nur eingeschränkt gibt. */ partial: number; score: number }

export const NEEDS: { id: Need; label: string; icon: string; purposes: Purpose[] }[] = [
  { id: 'leverage', label: 'Hebel und Futures', icon: 'speed', purposes: ['crypto', 'stocks', 'both'] },
  { id: 'orders', label: 'Stop-Loss und Limit', icon: 'front_hand', purposes: ['crypto', 'stocks', 'both'] },
  { id: 'plan', label: 'Sparplan', icon: 'event_repeat', purposes: ['crypto', 'stocks', 'both'] },
  { id: 'staking', label: 'Staking', icon: 'percent', purposes: ['crypto', 'both'] },
  { id: 'coins', label: 'Viele Coins', icon: 'apps', purposes: ['crypto', 'both'] },
];

/** Bis zu diesem Anteil am Auftrag gelten Kosten als niedrig bzw. mittel. Aktien sind üblicherweise billiger als Krypto. */
const LIMITS = { crypto: [0.4, 1], stocks: [0.15, 0.6] } as const;
/** Zusatz zur Grundgewichtung für das, was am wichtigsten ist. */
const EXTRA = 4;
const WEIGHTS: Record<Criterion['id'], number> = { cost: 2, safety: 2, stress: 2, tax: 1, app: 1, leverage: 2, orders: 2, plan: 2, staking: 2, coins: 2 };
/** Unbelegtes zählt zwischen „schwach“ und „mittel“: Es soll weder belohnt noch wie ein belegter Ausfall behandelt werden. */
const UNPROVEN = 1.5;

export function feeFor(fee: Fee, amount: number): number {
  if (fee.steps) return (fee.steps.find((s) => amount <= s.upTo) ?? fee.steps[fee.steps.length - 1]).fee;
  let total = Math.max((fee.fixed ?? 0) + (amount * (fee.percent ?? 0)) / 100, fee.min ?? 0);
  if (fee.capPercent !== undefined) total = Math.min(total, (amount * fee.capPercent) / 100);
  return total + (fee.small && amount < fee.small.below ? fee.small.extra : 0);
}

/** Angebote, die zum Zweck gehören. */
const wanted = (v: Venue, purpose: Purpose) => ({ crypto: purpose === 'stocks' ? undefined : v.crypto, stocks: purpose === 'crypto' ? undefined : v.stocks });

const feeAt = (offer: Offer | undefined, w: Wishes) => (offer ? feeFor(offer.local?.[w.home] ?? offer.fee, w.amount) : null);

export const moneyText = (value: number, home: Home): string => {
  const chf = home === 'CH';
  if (value > 0 && value < 0.01) return chf ? 'unter 1 Rappen' : 'unter 1 Cent';
  const whole = Number.isInteger(value) && value >= 10;
  return `${value.toLocaleString('de-DE', whole ? { maximumFractionDigits: 0 } : { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ${chf ? 'CHF' : '€'}`;
};
const percentText = (v: number) => `${v.toLocaleString('de-DE', { maximumFractionDigits: 2 })} %`;

/** Woraus sich die Gebühr ergibt, in einem Satzteil: „0,25 % vom Kaufbetrag“ oder „1,00 € je Kauf, egal wie groß“. */
export function rateText(fee: Fee, home: Home): string {
  const money = (v: number) => moneyText(v, home);
  if (fee.steps) return `je nach Kaufbetrag ${money(Math.min(...fee.steps.map((s) => s.fee)))} bis ${money(Math.max(...fee.steps.map((s) => s.fee)))}`;
  if (fee.small && !fee.fixed && !fee.percent) return `kostenlos ab ${money(fee.small.below)}, darunter ${money(fee.small.extra)} je Kauf`;
  if (!fee.percent) return fee.fixed ? `${money(fee.fixed)} je Kauf, egal wie groß` : 'kostenlos';
  const base = `${fee.fixed ? `${money(fee.fixed)} plus ` : ''}${percentText(fee.percent)} vom Kaufbetrag`;
  return [base, fee.min ? `mindestens ${money(fee.min)}` : '', fee.capPercent ? `höchstens ${percentText(fee.capPercent)}` : ''].filter((t) => !!t).join(', ');
}

/** Die Gebühr beider Seiten in Worten, je Seite ein Satzteil. */
export function ratesOf(v: Venue, w: Wishes): string[] {
  const { crypto, stocks } = wanted(v, w.purpose);
  const both = !!crypto && !!stocks;
  return ([['Krypto', crypto], ['Aktien', stocks]] as const).flatMap(([name, offer]) =>
    offer ? [`${both ? `${name}: ` : ''}${rateText(offer.local?.[w.home] ?? offer.fee, w.home)}${offer.spread ? ' plus Kursaufschlag' : ''}`] : []);
}

/** Beträge für die Beispiele; der eigene kommt dazu. */
export const AMOUNTS = [10, 100, 1000, 10_000];
/** Was Käufe verschiedener Größe kosten, damit niemand einen Prozentsatz im Kopf umrechnen muss. */
export function examplesOf(v: Venue, w: Wishes): { amount: number; cost: Cost }[] {
  return [...new Set([...AMOUNTS, w.amount])].sort((a, b) => a - b).map((amount) => ({ amount, cost: costOf(v, { ...w, amount }) }));
}

function costOf(v: Venue, w: Wishes): Cost {
  const { crypto, stocks } = wanted(v, w.purpose);
  return { crypto: feeAt(crypto, w), stocks: feeAt(stocks, w), open: !!(crypto?.spread || stocks?.spread) };
}

function costLevel(cost: Cost, amount: number): Level {
  const levels = (['crypto', 'stocks'] as const).flatMap((kind) => {
    const fee = cost[kind];
    if (fee === null) return [];
    const share = (fee / amount) * 100;
    return [share <= LIMITS[kind][0] ? 3 : share <= LIMITS[kind][1] ? 2 : 1];
  });
  return Math.min(...levels, cost.open ? 2 : 3) as Level;
}

const wantedNeeds = (w: Wishes) => NEEDS.filter((n) => w.needs.includes(n.id) && n.purposes.includes(w.purpose));

/** Was der Anbieter bei einer Funktion kann. Bei „beides“ zählt die schwächere Seite, Unbelegtes gilt nie als vorhanden. */
function needCriterion(v: Venue, w: Wishes, need: (typeof NEEDS)[number]): Criterion {
  const { crypto, stocks } = wanted(v, w.purpose);
  const at = (offer: Offer | undefined): Feature | undefined => {
    const feature = offer?.can?.[need.id];
    return feature?.except?.includes(w.home) ? { ...feature, level: 1 } : feature;
  };
  const sides = [{ name: 'Krypto', offer: crypto }, { name: 'Aktien', offer: need.purposes.includes('stocks') ? stocks : undefined }]
    .filter((s) => !!s.offer).map((s) => ({ name: s.name, feature: at(s.offer) }));
  const levels = sides.map((s) => s.feature?.level ?? null);
  const level: Level = levels.includes(1) ? 1 : levels.includes(null) ? null : (Math.min(...(levels as number[])) as Level);
  const text = sides.map((s) => `${sides.length > 1 ? `${s.name}: ` : ''}${s.feature?.text ?? 'Nicht belegt.'}`).join(' ');
  return { id: need.id, label: need.label, level, text, ...(level === 1 && need.id !== 'coins' && { word: 'fehlt' }) };
}

/** Bewertung nach festem Maßstab, in der Reihenfolge der Anzeige: zuerst, was die Person braucht. */
export function criteria(v: Venue, w: Wishes): Criterion[] {
  const { crypto, stocks } = wanted(v, w.purpose);
  const list: Criterion[] = [
    ...wantedNeeds(w).map((n) => needCriterion(v, w, n)),
    { id: 'cost', label: 'Kosten', level: costLevel(costOf(v, w), w.amount), text: [crypto?.how && stocks ? `Krypto: ${crypto.how}` : crypto?.how, stocks?.how && crypto ? `Aktien: ${stocks.how}` : stocks?.how].filter((t) => !!t).join(' ') },
    { id: 'safety', label: 'Schutz bei Pleite', level: v.cash === 'guarantee' ? 3 : v.cash === 'separate' ? 2 : null, text: v.safety },
    { id: 'stress', label: 'Erreichbar im Ansturm', level: v.stress.level, text: v.stress.text },
  ];
  if (stocks && (w.home === 'DE' || w.home === 'AT')) {
    const tax = stocks.tax?.[w.home];
    list.push({
      id: 'tax', label: 'Steuer auf Aktien', level: tax === undefined ? null : tax ? 3 : 1,
      text: tax === undefined ? 'Ob die Steuer automatisch abgeht, ist nicht belegt.' : tax ? 'Geht automatisch ab, meist musst du sie nicht selbst erklären.' : 'Geht nicht automatisch ab: Gewinne und Dividenden musst du selbst in der Steuererklärung angeben.',
    });
  }
  const provider = knownProvider(v.name);
  // Abruf und Datei der Kryptobörsen verstehen nur Coins.
  list.push(
    provider?.api && w.purpose === 'both' ? { id: 'app', label: 'Passt zu dieser App', level: 2, text: 'Krypto kommt von selbst in die App, Aktien nicht.' }
    : provider?.api && w.purpose === 'crypto' ? { id: 'app', label: 'Passt zu dieser App', level: 3, text: 'Buchungen kommen von selbst in die App.' }
    : provider?.export.direct && !provider.api ? { id: 'app', label: 'Passt zu dieser App', level: 2, text: 'Die App liest den Export des Anbieters direkt.' }
    : { id: 'app', label: 'Passt zu dieser App', level: 1, text: 'Buchungen kommen nur über die allgemeine Vorlage in die App.' },
  );
  return list;
}

/** Alle Anbieter, die es am Wohnort für den Zweck gibt, der passendste zuerst: erst, wer die meisten gewünschten Funktionen nachweislich und voll hat, dann die Bewertung, dann die Gebühr. */
export function rank(w: Wishes, venues: Venue[]): Ranked[] {
  const fits = (v: Venue) => {
    const { crypto, stocks } = wanted(v, w.purpose);
    if (w.purpose !== 'stocks' && !(crypto?.homes.includes(w.home) && (!w.wallet || crypto.wallet))) return false;
    return w.purpose === 'crypto' || !!stocks?.homes.includes(w.home);
  };
  return venues.filter(fits).map((venue) => {
    const list = criteria(venue, w);
    const weight = (c: Criterion) => WEIGHTS[c.id] + (c.id === w.priority ? EXTRA : 0);
    const score = list.reduce((sum, c) => sum + weight(c) * (c.level ?? UNPROVEN), 0) / list.reduce((sum, c) => sum + weight(c), 0);
    const missing = wantedNeeds(w).flatMap(({ id, label }): Missing[] => {
      const level = list.find((c) => c.id === id)!.level;
      return level === null || level === 1 ? [{ id, label, absent: level === 1 }] : [];
    });
    return { venue, criteria: list, cost: costOf(venue, w), missing, partial: list.filter((c) => c.level === 2 && w.needs.some((n) => n === c.id)).length, score };
  }).sort((a, b) => a.missing.length - b.missing.length || a.partial - b.partial || b.score - a.score || total(a.cost) - total(b.cost));
}

const total = (c: Cost) => (c.crypto ?? 0) + (c.stocks ?? 0);

/** Zweites Konto für den Fall, dass das erste ausfällt: der nächstbeste Anbieter mit eigener Technik. */
export function reserveFor(ranked: Ranked[]): Ranked | null {
  return ranked.find((r) => r.venue.system !== ranked[0].venue.system) ?? null;
}
