import { Metal, WealthClass, WealthGroupView, WealthHistoryView, WealthPosition, WealthView } from '../../core/api/wealth-api';
import { LivePrices } from '../../core/live/live-prices';
import { addDays, dayNumber } from '../../core/charts/scales';

export interface WealthClassInfo {
  id: WealthClass;
  label: string;
  icon: string;
  /** Beispiel im Namensfeld. */
  example: string;
}

/** Alle Bereiche in der Reihenfolge der Anzeige. */
export const WEALTH_CLASSES: WealthClassInfo[] = [
  { id: 'Crypto', label: 'Krypto', icon: 'currency_bitcoin', example: 'z. B. Bitcoin auf der Hardware-Wallet' },
  { id: 'Securities', label: 'Aktien und Fonds', icon: 'show_chart', example: 'z. B. Depot bei der Hausbank' },
  { id: 'Cash', label: 'Geld', icon: 'payments', example: 'z. B. Tagesgeld, Girokonto, Bargeld' },
  { id: 'RealEstate', label: 'Immobilien', icon: 'home_work', example: 'z. B. Eigentumswohnung' },
  { id: 'Metals', label: 'Gold und Edelmetalle', icon: 'diamond', example: 'z. B. 2 Unzen Gold' },
  { id: 'Other', label: 'Sonstiges', icon: 'category', example: 'z. B. Auto, Uhr, Sammlung' },
  { id: 'Debt', label: 'Schulden', icon: 'credit_card', example: 'z. B. Kredit, Studiendarlehen' },
];

export const classInfo = (id: WealthClass): WealthClassInfo => WEALTH_CLASSES.find((c) => c.id === id)!;

/** Edelmetalle mit dem üblichen Feingehalt eines Barrens in Tausendsteln. */
export const METALS: { id: Metal; label: string; fineness: number }[] = [
  { id: 'Gold', label: 'Gold', fineness: 999.9 },
  { id: 'Silver', label: 'Silber', fineness: 999 },
  { id: 'Platinum', label: 'Platin', fineness: 999.5 },
  { id: 'Palladium', label: 'Palladium', fineness: 999.5 },
];

/** Nach so vielen Tagen fragt die App nach, ob ein selbst eingetragener Wert noch stimmt. */
const TRUSTED_DAYS: Record<WealthClass, number> = { Crypto: 60, Securities: 60, Cash: 60, Debt: 90, Metals: 180, RealEstate: 365, Other: 365 };

/** Selbst eingetragener Wert, der alt ist und nicht von selbst weiterläuft. */
export const isOutdated = (p: WealthPosition, today: string): boolean =>
  p.basis === 'Manual' && !p.metal && !p.loan && p.valuedOn !== null && dayNumber(today) - dayNumber(p.valuedOn) > TRUSTED_DAYS[p.class];

/** Derselbe Coin auf mehreren Konten wird eine Zeile. Fehlt irgendwo der Kaufpreis, bleibt er insgesamt offen. */
export function mergeCoins(positions: WealthPosition[]): WealthPosition[] {
  const merged = new Map<string, WealthPosition>();
  const plus = (a: number | null, b: number | null) => (a === null || b === null ? null : a + b);
  for (const p of positions) {
    const key = p.class === 'Crypto' && p.basis !== 'Manual' && p.basis !== 'Estimated' ? (p.symbol ?? `${p.name}:${p.coin}`) : `${merged.size}`;
    const m = merged.get(key);
    merged.set(key, m
      ? { ...m, account: [m.account, p.account].filter(Boolean).join(', '), quantity: plus(m.quantity, p.quantity), valueEur: plus(m.valueEur, p.valueEur), costEur: plus(m.costEur, p.costEur) }
      : p);
  }
  return [...merged.values()].sort((a, b) => (b.valueEur ?? -1) - (a.valueEur ?? -1));
}

/** Coins, deren Kurs laufend gebraucht wird. */
export const coinsOf = (v: WealthView): string[] => v.groups.flatMap((g) => g.positions.flatMap((p) => p.coin ?? []));

/** Kurse je Coin für Bestände laut Buchungen: die der Seite, dazu laufende für Coins, die dort nicht vorkommen. `null`, solange es gar keine gibt. */
export function pricesOf(v: WealthView, live: LivePrices | null): Record<string, number> | null {
  const shown = v.groups.flatMap((g) => g.positions).flatMap((p) => (p.class === 'Crypto' && p.symbol && p.priceEur !== null ? [[p.symbol, p.priceEur] as const] : []));
  const prices = { ...(live?.atUtc ? live.eurPrices : {}), ...Object.fromEntries(shown) };
  return Object.keys(prices).length > 0 ? prices : null;
}

/** Rechnet Werte und Summen mit den neuesten Kursen nach. Coins ohne neuen Kurs behalten ihren Stand. */
export function withLive(v: WealthView, live: LivePrices | null): WealthView {
  if (!live?.atUtc) return v;
  const groups = v.groups.map((g) => {
    const positions = g.positions.map((p) => {
      const price = p.coin === null ? undefined : live.eurPrices[p.coin];
      if (price === undefined || p.coinPerUnit === null) return p;
      const priceEur = price * p.coinPerUnit;
      return { ...p, priceEur, valuedOn: p.class === 'Crypto' ? null : p.valuedOn, valueEur: p.quantity === null ? null : priceEur * p.quantity };
    });
    const sum = positions.reduce((s, p) => s + (p.valueEur ?? 0), 0);
    return { ...g, positions, valueEur: g.class === 'Debt' ? -sum : sum, withoutValue: [...new Set(positions.filter((p) => p.valueEur === null).map((p) => p.name))] };
  });
  return { ...v, atUtc: live.atUtc, groups, totalEur: groups.reduce((s, g) => s + g.valueEur, 0) };
}

/** Wert und eingezahltes Geld je Tag eines Bereichs oder von allem; `paid` nur, wenn es Buchungen gibt. */
export interface Course { start: string; values: (number | null)[]; paid: (number | null)[] | null }

/** Beginnt mit dem ersten bekannten Tag. Der letzte Tag bekommt die laufenden Werte; eine Kursänderung ist Gewinn, kein eingezahltes Geld. */
export function courseOf(h: WealthHistoryView, pick: WealthClass | 'all', view: WealthView | null = null): Course {
  const classes = h.classes.filter((c) => pick === 'all' || c.class === pick);
  const values = Array.from({ length: Math.max(0, ...classes.map((c) => c.values.length)) }, (_, i) => {
    const known = classes.map((c) => c.values[i]).filter((v) => v !== null);
    return known.length > 0 ? known.reduce((s, v) => s + v, 0) : null;
  });
  const paid = classes.some((c) => c.gain) ? values.map((v, i) => (v === null ? null : v - classes.reduce((s, c) => s + (c.gain?.[i] ?? 0), 0))) : null;
  const groups = view?.groups.filter((g) => classes.some((c) => c.class === g.class)) ?? [];
  if (groups.length > 0 && groups.length === classes.length && !missesPrices(h, view!)) values[values.length - 1] = groups.reduce((s, g) => s + g.valueEur, 0);
  const first = Math.max(0, values.findIndex((v) => v !== null));
  return { start: addDays(h.start, first), values: values.slice(first), paid: paid?.slice(first) ?? null };
}

/** Fehlt gerade der Kurs eines Coins, den der Verlauf kennt? Dann wäre der Unterschied kein Verlust, sondern eine Lücke. */
const missesPrices = (h: WealthHistoryView, view: WealthView): boolean =>
  view.groups.some((g) => g.positions.some((p) => p.class === 'Crypto' && (p.basis === 'Exchange' || p.basis === 'Bookings') && p.quantity !== null && p.valueEur === null && !h.withoutPrice.includes(p.name)));

/** Wert eines Bereichs; `null`, wenn zu keiner Position einer bekannt ist, denn 0 € wäre falsch. */
export const valueOf = (g: WealthGroupView): number | null => (g.positions.length > 0 && g.positions.every((p) => p.valueEur === null) ? null : g.valueEur);

/** Ob überhaupt ein Wert bekannt ist; sonst wäre „0 €“ falsch. */
export const isKnown = (view: WealthView): boolean => view.groups.some((g) => valueOf(g) !== null);

/** Ob ein laufender Kurs im Spiel ist. Ohne ihn hieße der Stand zu Unrecht „live“; ganz ohne Coins gilt der Zeitpunkt des Abrufs. */
export function isLive(view: WealthView): boolean {
  const coins = view.groups.flatMap((g) => g.positions).filter((p) => p.coin !== null);
  return coins.length === 0 || coins.some((p) => p.priceEur !== null && p.valuedOn === null);
}

const berlinDay = new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Berlin' });
/** Tag in Berlin zu einem Zeitpunkt, z. B. „2026-12-28“. */
export const dayIn = (at: string | number): string => berlinDay.format(new Date(at));

/** Ob der letzte Tag des Verlaufs der Tag der laufenden Werte ist; sonst verglichen Zeiträume wie „heute“ mit dem falschen Tag. */
export function isCurrent(h: WealthHistoryView, view: WealthView): boolean {
  const days = Math.max(0, ...h.classes.map((c) => c.values.length));
  return days > 0 && addDays(h.start, days - 1) === berlinDay.format(new Date(view.atUtc));
}

/** Ob sich „heute“ mit dem Verlauf vergleichen lässt: derselbe Tag und keine fehlenden Kurse. */
export const isComparable = (h: WealthHistoryView, view: WealthView): boolean => isCurrent(h, view) && !missesPrices(h, view);

/** Meldet je Tag einmal, dass der Verlauf von gestern ist: Die Seite bleibt oft über Mitternacht offen. */
export function dayWatch(): (h: WealthHistoryView | null, view: WealthView | null) => boolean {
  let asked = '';
  return (h, view) => {
    if (!h || !view || isCurrent(h, view)) return false;
    const day = berlinDay.format(new Date(view.atUtc));
    if (day === asked) return false;
    asked = day;
    return true;
  };
}

export interface Change { value: number; gain: number | null; paid: number }

/** Veränderung vom Ende des Tages `from` bis Tag `to`; `null` meint die Zeit vor der ersten Buchung, als noch nichts da war. */
export function changeIn(c: Course, from: number | null, to: number): Change {
  const at = (list: (number | null)[] | null, i: number) => list?.[i] ?? 0;
  const [v0, p0] = from === null ? [0, 0] : [at(c.values, from), at(c.paid, from)];
  const value = at(c.values, to) - v0;
  const paid = c.paid ? at(c.paid, to) - p0 : 0;
  return { value, paid, gain: c.paid ? value - paid : null };
}

/**
 * Rendite von Tag `from` bis `to` in Prozent, gewichtet nach dem Geld, das jeweils drin steckte (interner Zinsfuß): Eine Einzahlung zählt ab ihrem Tag, eine Auszahlung bis zu ihrem Tag.
 * `yearly` erst ab einem Jahr, sonst wäre es Hochrechnung. `null`, wenn sich keine angeben lässt, etwa weil der Wert unter 0 lag.
 */
export function returnIn(c: Course, from: number | null, to: number): { percent: number; yearly: number | null } | null {
  const start = from ?? -1;
  const days = to - start;
  const [first, last] = [start < 0 ? 0 : (c.values[start] ?? 0), c.values[to] ?? 0];
  if (!c.paid || days < 1 || first < 0 || last < 0) return null;
  const flows: { eur: number; share: number }[] = first > 0 ? [{ eur: first, share: 1 }] : [];
  let before = start < 0 ? 0 : (c.paid[start] ?? 0);
  for (let i = start + 1; i <= to; i++) {
    const eur = (c.paid[i] ?? before) - before;
    before += eur;
    if (Math.abs(eur) >= 0.005) flows.push({ eur, share: (to - i + (eur > 0 ? 1 : 0)) / days });
  }
  if (!flows.some((f) => f.eur > 0)) return null;
  const rest = (x: number) => flows.reduce((s, f) => s + f.eur * x ** f.share, -last);
  // Vom Nullgewinn nach außen suchen: Bei mehreren Lösungen ist die nächste die sinnvolle.
  const steps = [...Array.from({ length: 60 }, (_, i) => 1.15 ** i), Infinity];
  for (let i = 1; i < steps.length - 1; i++) {
    for (const [a, b] of [[steps[i - 1], steps[i]], [1 / steps[i], 1 / steps[i - 1]]]) {
      if (rest(a) * rest(b) > 0) continue;
      let [low, high] = [a, b];
      const rising = rest(high) >= rest(low);
      for (let k = 0; k < 60; k++) {
        const middle = (low + high) / 2;
        if (rest(middle) >= 0 === rising) high = middle;
        else low = middle;
      }
      return { percent: (high - 1) * 100, yearly: days >= 365 ? (high ** (365 / days) - 1) * 100 : null };
    }
  }
  return null;
}

export interface Period { label: string; eur: number; percent: number | null }

/** Gewinn der letzten Tage („heute“ ab 0 Uhr) ohne Ein- und Auszahlungen; Zeiträume vor dem ersten Tag entfallen. */
export function periods(c: Course): Period[] {
  const last = c.values.length - 1;
  if (!c.paid) return [];
  return [{ label: 'heute', days: 1 }, { label: 'in 7 Tagen', days: 7 }, { label: 'in 30 Tagen', days: 30 }, { label: 'in einem Jahr', days: 365 }].flatMap(({ label, days }) => {
    const from = last - days;
    if (from < 0 || c.values[from] === null) return [];
    return [{ label, eur: changeIn(c, from, last).gain!, percent: returnIn(c, from, last)?.percent ?? null }];
  });
}
