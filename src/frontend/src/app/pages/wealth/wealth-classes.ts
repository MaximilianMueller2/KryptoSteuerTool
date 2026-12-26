import { WealthClass, WealthDay, WealthPosition } from '../../core/api/wealth-api';
import { dayNumber, daysBetween } from '../../core/charts/scales';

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
  { id: 'Cash', label: 'Geld', icon: 'savings', example: 'z. B. Tagesgeld, Girokonto, Bargeld' },
  { id: 'RealEstate', label: 'Immobilien', icon: 'home_work', example: 'z. B. Eigentumswohnung' },
  { id: 'Metals', label: 'Gold und Edelmetalle', icon: 'diamond', example: 'z. B. 2 Unzen Gold' },
  { id: 'Other', label: 'Sonstiges', icon: 'category', example: 'z. B. Auto, Uhr, Sammlung' },
  { id: 'Debt', label: 'Schulden', icon: 'credit_card', example: 'z. B. Kredit, Studiendarlehen' },
];

export const classInfo = (id: WealthClass): WealthClassInfo => WEALTH_CLASSES.find((c) => c.id === id)!;

/** Derselbe Coin auf mehreren Konten wird eine Zeile. Fehlt irgendwo der Kaufpreis, bleibt er insgesamt offen. */
export function mergeCoins(positions: WealthPosition[]): WealthPosition[] {
  const merged = new Map<string, WealthPosition>();
  const plus = (a: number | null, b: number | null) => (a === null || b === null ? null : a + b);
  for (const p of positions) {
    const key = p.class === 'Crypto' && p.basis !== 'Manual' ? (p.symbol ?? p.name) : `${merged.size}`;
    const m = merged.get(key);
    merged.set(key, m
      ? { ...m, account: [m.account, p.account].filter(Boolean).join(', '), quantity: plus(m.quantity, p.quantity), valueEur: plus(m.valueEur, p.valueEur), costEur: plus(m.costEur, p.costEur) }
      : p);
  }
  return [...merged.values()].sort((a, b) => (b.valueEur ?? -1) - (a.valueEur ?? -1));
}

export interface Change { label: string; eur: number; percent: number | null }

/** Veränderung zum letzten festgehaltenen Stand, der mindestens so viele Tage zurückliegt; ohne passenden Stand entfällt sie. */
export function changes(history: WealthDay[]): Change[] {
  const now = history[history.length - 1];
  if (!now) return [];
  return [{ label: 'seit gestern', days: 1 }, { label: 'in 7 Tagen', days: 7 }, { label: 'in 30 Tagen', days: 30 }, { label: 'in einem Jahr', days: 365 }].flatMap((c) => {
    // Höchstens zwei Tage daneben, sonst stimmt die Beschriftung nicht.
    const before = history.filter((h) => daysBetween(h.day, now.day) >= c.days && daysBetween(h.day, now.day) <= c.days + 2).pop();
    if (!before || (c.days === 1 && daysBetween(before.day, now.day) !== 1)) return [];
    const eur = now.totalEur - before.totalEur;
    return [{ label: c.label, eur, percent: before.totalEur > 0 ? (eur / before.totalEur) * 100 : null }];
  });
}

/** Tageswerte ab dem ersten Tag; Tage ohne Stand behalten den letzten bekannten Wert. */
export function daily(history: WealthDay[], pick: WealthClass | 'all'): { start: string; values: number[] } {
  const start = history[0].day;
  const values: number[] = [];
  for (const h of history) {
    const index = dayNumber(h.day) - dayNumber(start);
    while (values.length < index) values.push(values[values.length - 1]);
    values[index] = pick === 'all' ? h.totalEur : (h.byClass[pick] ?? 0);
  }
  return { start, values };
}
