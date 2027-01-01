import { Payment, PaymentCategory, SpendingMonth, SpendingView } from '../../core/api/finance-api';
import { isCovered } from '../wealth/cash-flow/flow-topics';

export interface CategoryInfo { id: PaymentCategory; label: string; icon: string }

/** Kategorien in der Reihenfolge der Auswahl; angezeigt wird nach Betrag. */
export const CATEGORIES: CategoryInfo[] = [
  { id: 'Housing', label: 'Wohnen und Garten', icon: 'home' },
  { id: 'Groceries', label: 'Lebensmittel', icon: 'shopping_basket' },
  { id: 'EatingOut', label: 'Essen gehen', icon: 'restaurant' },
  { id: 'Transport', label: 'Auto und Verkehr', icon: 'directions_car' },
  { id: 'Travel', label: 'Reisen', icon: 'flight' },
  { id: 'Shopping', label: 'Einkaufen', icon: 'shopping_bag' },
  { id: 'Digital', label: 'Handy, Internet, Apps', icon: 'devices' },
  { id: 'Leisure', label: 'Freizeit', icon: 'sports_esports' },
  { id: 'Health', label: 'Gesundheit und Pflege', icon: 'health_and_safety' },
  { id: 'Insurance', label: 'Versicherungen', icon: 'verified_user' },
  { id: 'Education', label: 'Bildung und Kinder', icon: 'school' },
  { id: 'Pets', label: 'Haustiere', icon: 'pets' },
  { id: 'Gifts', label: 'Geschenke, Familie und Spenden', icon: 'redeem' },
  { id: 'Loans', label: 'Kredite und Bankgebühren', icon: 'credit_card' },
  { id: 'Repayment', label: 'Geliehenes Geld zurückzahlen', icon: 'handshake' },
  { id: 'Government', label: 'Ämter und Steuern', icon: 'account_balance' },
  { id: 'Cash', label: 'Bargeld', icon: 'payments' },
  { id: 'Other', label: 'Sonstiges', icon: 'more_horiz' },
  { id: 'Unknown', label: 'Nicht zugeordnet', icon: 'help' },
  { id: 'Income', label: 'Einnahmen', icon: 'south_west' },
  { id: 'Saving', label: 'Gespart und angelegt', icon: 'payments' },
  { id: 'Moved', label: 'Umgebucht', icon: 'swap_horiz' },
  { id: 'Borrowed', label: 'Geliehen bekommen', icon: 'handshake' },
];
export const INFO = new Map(CATEGORIES.map((c) => [c.id, c]));
/** Das zählt nicht als Ausgabe. */
export const NOT_SPENT: PaymentCategory[] = ['Income', 'Moved', 'Saving', 'Borrowed'];
/** Geld, das dem Nutzer weiter gehört. */
export const isKept = (id: PaymentCategory): boolean => id === 'Moved' || id === 'Saving';
/** So viele volle Monate braucht es, bevor „üblich“ etwas sagt. */
const MIN_USUAL = 3;
/** Kleinere Abweichungen sind Alltag. */
const [MIN_CHANGE, MIN_CHANGE_EUR] = [0.2, 15];

export const isUnusual = (spent: number, usual: number): boolean => Math.abs(spent - usual) >= MIN_CHANGE_EUR && Math.abs(spent - usual) >= MIN_CHANGE * usual;

export const totalOf = (m: SpendingMonth): number => Object.values(m.spent).reduce((s, v) => s + v, 0);

const exact = new Intl.NumberFormat('de-DE', { style: 'currency', currency: 'EUR' });
/** Auf den Cent genau: Am Betrag erkennt man die Zahlung wieder. */
export const exactEur = (v: number): string => exact.format(v);

const lastDay = (month: string): string => new Date(Date.UTC(+month.slice(0, 4), +month.slice(5, 7), 0)).toISOString().slice(0, 10);

/** Ob ein Monat ganz bekannt ist: Der erste mit Zahlungen und der laufende sind es nie sicher. */
export const isWhole = (m: SpendingMonth, view: SpendingView): boolean => m.month !== view.months[0].month && lastDay(m.month) <= view.knownUntil;

export function medianOf(values: number[]): number {
  const sorted = [...values].sort((a, b) => a - b);
  const mid = sorted.length >> 1;
  return sorted.length % 2 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
}

/** Üblicher Betrag: Mitte der bis zu zwölf vollen Monate davor. Monate ohne Bank gelten nicht als Vergleich für Monate mit Bank. `null`, solange es zu wenige sind. */
export function usualOf(view: SpendingView, month: string, value: (m: SpendingMonth) => number): number | null {
  const covered = (m: SpendingMonth) => isCovered(m.month.slice(0, 7), view.bankSince);
  const target = view.months.find((m) => m.month === month);
  if (!target) return null;
  const before = view.months.filter((m) => m.month < month && isWhole(m, view) && covered(m) === covered(target)).slice(-12);
  return before.length < MIN_USUAL ? null : medianOf(before.map(value));
}

/** Namen der eigenen Konten je Kennung. */
export type AccountNames = ReadonlyMap<string, string>;
const NO_NAMES: AccountNames = new Map();
const accountOf = (p: Payment, accounts: AccountNames): string | null => (p.move?.other ? accounts.get(p.move.other) ?? null : null);

/** Zahlungen beim selben Laden, neueste zuerst; `total` mit Vorzeichen. */
export interface ShopGroup { key: string; name: string; payments: Payment[]; total: number; note: string }

/** Fasst Zahlungen je Laden zusammen, eigene Überweisungen je Konto, größter Betrag zuerst. */
export function shopsOf(payments: Payment[], eur: (v: number) => string, accounts: AccountNames = NO_NAMES): ShopGroup[] {
  const groups = new Map<string, Payment[]>();
  for (const p of payments) {
    const key = accountOf(p, accounts) ?? p.shop?.key ?? p.merchant ?? '';
    groups.set(key, [...(groups.get(key) ?? []), p]);
  }
  return [...groups].map(([key, list]) => {
    const total = list.reduce((s, p) => s + p.amount, 0);
    return { key, name: accountOf(list[0], accounts) ?? titleOf(list[0], 'Ohne Namen'), payments: list, total, note: `${list.length} Zahlungen, im Schnitt ${eur(Math.abs(total) / list.length)}` };
  }).sort((a, b) => Math.abs(b.total) - Math.abs(a.total));
}

/** Banken hängen bei Kartenzahlungen Straße, Ort und Land an den Namen: „Laden/Straße/Ort/DE“. */
const ADDRESS = /^[^/]+\/(.*)\/\s*[A-Z]{2,3}\s*$/;
const CARD = /^(\d{4})-(\d\d)-(\d\d)T(\d\d:\d\d)(?::\d\d)?\s+Debitk\.\s*\d+(?:\s+\d{4}-\d\d)?(?:\s+(.+))?$/;
/** Nummern, die PayPal vor den Zweck setzt; sie sagen niemandem etwas und verdrängen den Rest aus der Zeile. */
const PAYPAL = /^\d{10,}[ /]PP\.\d+\.PP[ /]\.?[\s,]*/;

/** Dahinter hätte der Laden stehen sollen. */
const NO_SHOP = /^Ihr Einkauf bei\s*$/i;

export const titleOf = (p: Payment, unnamed = p.move ? 'Überweisung' : p.amount > 0 ? 'Gutschrift' : 'Zahlung'): string => p.shop?.name ?? p.merchant ?? unnamed;

/** Was die Bank sonst noch nennt, lesbar: Schreibweise oder Ort der Filiale, Uhrzeit der Kartenzahlung, Verwendungszweck. */
export function detailOf(p: Payment, accounts: AccountNames = NO_NAMES): string {
  const place = p.merchant?.match(ADDRESS)?.[1].split('/').map((s) => s.trim()).filter(Boolean).join(', ');
  const branch = place ?? (p.merchant !== titleOf(p) ? p.merchant : null);
  const card = p.purpose?.match(CARD);
  // Ohne Uhrzeit schicken Banken Mitternacht.
  const paid = card ? [`Karte ${card[3]}.${card[2]}.${card[4] === '00:00' ? '' : `, ${card[4]} Uhr`}`, card[5]] : [p.purpose?.replace(PAYPAL, '').replace(NO_SHOP, '')];
  const parts = [branch, ...paid, moveOf(p, accounts), p.basis === 'Ai' ? 'von der KI zugeordnet' : p.basis === 'Likely' ? 'vermutet' : null].filter((x): x is string => !!x);
  // Manche Läden schreiben ihren Namen auch in den Zweck.
  return parts.filter((x, i) => parts.findIndex((y) => y.toLowerCase() === x.toLowerCase()) === i).join(' · ');
}

/** Wohin eine eigene Überweisung ging und woran die App sie erkannt hat. */
function moveOf(p: Payment, accounts: AccountNames): string | null {
  const { move } = p;
  if (!move) return null;
  const name = accountOf(p, accounts);
  const other = `${p.amount < 0 ? 'auf' : 'von'} ${name ? `„${name}“` : 'ein eigenes Konto'}`;
  const day = move.otherDay && move.otherDay !== p.day ? `dort am ${move.otherDay.slice(8)}.${move.otherDay.slice(5, 7)}.` : null;
  if (move.basis === 'Iban') return day ? `${other}, ${day}` : other;
  return `${move.likely ? 'vermutlich ' : ''}${other}: gleicher Betrag${day ? `, ${day}` : ' am selben Tag'}`;
}

export interface CategoryRow extends CategoryInfo {
  spent: number;
  /** Balken im Verhältnis zur größten Kategorie, in Prozent. */
  bar: number;
  /** Mittel je Monat (mehrere Monate) oder Vergleich mit dem üblichen Monat (ein Monat). */
  note: { text: string; tone: 'more' | 'less' | 'same' } | null;
  payments: Payment[];
  /** Anteil am Einkommen oder an den Ausgaben, etwa „12 %“. */
  share?: string;
}
export interface SpendingSummary { spent: number; average: number | null; usual: number | null; rows: CategoryRow[]; others: CategoryRow[]; unknown: number; /** Ausgaben, deren Kategorie die App nur vermutet. */ likely: number;
  /** Zur Seite gelegt, positiv; `null` ohne solche Überweisungen. */ saved: CategoryRow | null }

/** Kategorien der gewählten Monate, größte zuerst; Nicht Zugeordnetes steht am Ende. */
export function summaryOf(view: SpendingView, months: SpendingMonth[], eur: (v: number) => string): SpendingSummary {
  const keys = new Set(months.map((m) => m.month.slice(0, 7)));
  const payments = new Map<PaymentCategory, Payment[]>();
  for (const p of view.payments) if (keys.has(p.day.slice(0, 7))) payments.set(p.category, [...(payments.get(p.category) ?? []), p]);
  const whole = months.filter((m) => isWhole(m, view));
  const mean = (value: (m: SpendingMonth) => number) => (months.length > 1 && whole.length > 1 ? whole.reduce((s, m) => s + value(m), 0) / whole.length : null);
  const single = months.length === 1 && isWhole(months[0], view) ? months[0] : null;
  const rows = [...payments].filter(([id]) => !NOT_SPENT.includes(id)).map(([id, list]) => {
    const value = (m: SpendingMonth) => m.spent[id] ?? 0;
    const spent = months.reduce((s, m) => s + value(m), 0);
    return { ...INFO.get(id)!, spent, bar: 0, note: noteOf(spent, mean(value), single && usualOf(view, single.month, value), eur), payments: list };
  }).sort((a, b) => Number(a.id === 'Unknown') - Number(b.id === 'Unknown') || b.spent - a.spent);
  const largest = Math.max(0, ...rows.map((r) => r.spent));
  return {
    spent: months.reduce((s, m) => s + totalOf(m), 0), average: mean(totalOf), usual: single && usualOf(view, single.month, totalOf),
    rows: rows.map((r) => ({ ...r, bar: largest > 0 ? (Math.max(0, r.spent) / largest) * 100 : 0 })),
    saved: payments.has('Saving') ? { ...INFO.get('Saving')!, spent: months.reduce((s, m) => s + (m.saved ?? 0), 0), bar: 0, note: noteOf(0, mean((m) => m.saved ?? 0), null, eur), payments: payments.get('Saving')! } : null,
    others: NOT_SPENT.flatMap((id) => (id !== 'Saving' && payments.has(id) ? [{ ...INFO.get(id)!, spent: payments.get(id)!.reduce((s, p) => s + p.amount, 0), bar: 0, note: null, payments: payments.get(id)! }] : [])),
    unknown: payments.get('Unknown')?.length ?? 0, likely: rows.reduce((s, r) => s + r.payments.filter((p) => p.basis === 'Likely').length, 0),
  };
}

function noteOf(spent: number, average: number | null, usual: number | null, eur: (v: number) => string): CategoryRow['note'] {
  if (average !== null) return { text: `im Schnitt ${eur(average)} im Monat`, tone: 'same' };
  if (usual === null) return null;
  const change = spent - usual;
  if (!isUnusual(spent, usual)) return { text: 'wie üblich', tone: 'same' };
  return change > 0 ? { text: `${eur(change)} mehr als üblich`, tone: 'more' } : { text: `${eur(-change)} weniger als üblich`, tone: 'less' };
}
