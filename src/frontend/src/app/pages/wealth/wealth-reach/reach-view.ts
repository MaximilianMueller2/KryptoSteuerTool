import { WealthClass, WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { valueOf } from '../wealth-classes';

/** Womit man leben könnte, in der Reihenfolge, in der man es anfassen würde: erst das Konto, dann, was sich verkaufen lässt. */
const USABLE: { id: WealthClass; label: string; note: string; color: string }[] = [
  { id: 'Cash', label: 'Geld', note: 'sofort verfügbar', color: 'var(--ks-c1)' },
  { id: 'Securities', label: 'Aktien und Fonds', note: 'erst nach einem Verkauf, zum Kurs des Tages', color: 'var(--ks-c2)' },
  { id: 'Metals', label: 'Gold und Edelmetalle', note: 'erst nach einem Verkauf', color: 'var(--ks-c5)' },
  { id: 'Crypto', label: 'Krypto', note: 'erst nach einem Verkauf, der Kurs schwankt stark', color: 'var(--ks-c3)' },
];
/** Darin wohnt man, oder es findet sich nicht gleich jemand, der es kauft. */
const TIED: { id: WealthClass; label: string }[] = [{ id: 'RealEstate', label: 'Immobilien' }, { id: 'Other', label: 'Sonstiges' }];

/** Weiter zu rechnen hat keinen Sinn: Preise und Leben ändern sich. */
export const LONGEST = 600;
/** Länge der Zeitleiste in Monaten und ihre Striche. Feste Stufen, damit ein kurzer Balken auch kurz aussieht. */
const SCALES: [number, number[]][] = [[12, [3, 6, 9, 12]], [24, [6, 12, 18, 24]], [60, [12, 24, 36, 48, 60]], [120, [24, 48, 72, 96, 120]], [240, [60, 120, 180, 240]], [LONGEST, [120, 240, 360, 480, 600]]];

export interface ReachPart { id: WealthClass; label: string; note: string; color: string; eur: number; /** Breite in Prozent der Zeitleiste. */ width: number; /** „bis April 2028“. */ until: string }
export interface Reach { months: number; parts: ReachPart[]; ticks: { at: number; label: string }[]; tied: { label: string; eur: number }[]; debts: number }

const eurOf = (v: WealthView, id: WealthClass): number => { const g = v.groups.find((x) => x.class === id); return g ? (valueOf(g) ?? 0) : 0; };
/** Was sich in absehbarer Zeit ausgeben ließe. Ein überzogenes Konto zählt dagegen. */
export const usableOf = (v: WealthView): number => USABLE.reduce((s, c) => s + eurOf(v, c.id), 0);

const month = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric', timeZone: 'UTC' });
/** Der letzte Monat, für den es noch ganz reicht. */
function untilOf(months: number, today: string): string {
  if (months >= LONGEST) return 'länger als 50 Jahre';
  if (months < 1) return 'keinen ganzen Monat';
  const [y, m] = today.split('-').map(Number);
  return `bis ${month.format(new Date(Date.UTC(y, m - 1 + Math.floor(months), 1)))}`;
}

/** „3 Jahre und 4 Monate“, immer abgerundet. */
export function durationOf(months: number): string {
  const whole = Math.floor(months);
  if (whole < 1) return 'Weniger als einen Monat';
  if (whole >= LONGEST) return 'Länger als 50 Jahre';
  const [years, rest] = [Math.floor(whole / 12), whole % 12];
  const parts = [years ? `${years} ${years === 1 ? 'Jahr' : 'Jahre'}` : '', rest ? `${rest} ${rest === 1 ? 'Monat' : 'Monate'}` : ''];
  return years >= 10 ? parts[0] : parts.filter(Boolean).join(' und ');
}

/** Wie lange das verfügbare Vermögen bei gleichen Ausgaben reicht. `null` ohne Ausgaben oder wenn nichts verfügbar ist. */
export function reachOf(v: WealthView, costs: number | null, today: string): Reach | null {
  const usable = usableOf(v);
  if (!costs || costs <= 0 || usable <= 0) return null;
  const months = usable / costs;
  const [end, marks] = SCALES.find(([to]) => months <= to) ?? SCALES.at(-1)!;
  // Ein überzogenes Konto wird zuerst ausgeglichen; was danach kommt, reicht entsprechend kürzer.
  let eur = 0;
  let shown = 0;
  const parts = USABLE.flatMap((c) => {
    const value = eurOf(v, c.id);
    eur += value;
    if (value <= 0 || eur <= 0) return [];
    const to = Math.min(100, (eur / costs / end) * 100);
    const width = to - shown;
    shown = to;
    return [{ ...c, eur: value, width, until: untilOf(eur / costs, today) }];
  });
  const years = end > 24;
  const ticks = marks.map((m) => ({ at: (m / end) * 100, label: m === end ? (years ? `${m / 12} Jahre` : `${m} Monate`) : `${years ? m / 12 : m}` }));
  return { months, parts, ticks, tied: TIED.map((t) => ({ label: t.label, eur: eurOf(v, t.id) })).filter((t) => t.eur > 0), debts: Math.max(0, -eurOf(v, 'Debt')) };
}

/** Dasselbe vor einem Jahr, mit den Ausgaben von heute. `null`, wenn damals ein Bereich noch nicht erfasst war: Dann wäre der Unterschied kein Fortschritt. */
export function yearAgo(h: WealthHistoryView | null, v: WealthView, costs: number | null): number | null {
  if (!h || h.refreshing || h.incomplete || !costs || costs <= 0) return null;
  let eur = 0;
  for (const c of USABLE) {
    const now = eurOf(v, c.id);
    const values = h.classes.find((x) => x.class === c.id)?.values;
    const then = values?.[values.length - 1 - 365] ?? null;
    if (then === null) { if (now !== 0) return null; continue; }
    eur += then;
  }
  return eur > 0 ? eur / costs : null;
}
