import { Payment, PaymentCategory } from '../../../core/api/finance-api';
import { formatDay } from '../../../core/charts/scales';
import { AccountNames, detailOf, titleOf } from '../spending-view';

const exact = new Intl.NumberFormat('de-DE', { style: 'currency', currency: 'EUR' });
/** Auf den Cent genau: Am Betrag erkennt man die Zahlung wieder. */
export const exactEur = (v: number): string => exact.format(v);

/** Eine Frage: alle Zahlungen an einen Laden oder eine einzelne, wenn nur der Zahlungsdienst bekannt ist. */
export interface UnclearRow { key: string; payment: Payment; /** Gilt für alle Zahlungen dort, auch künftige. */ all: boolean; name: string; note: string; spent: number; category: PaymentCategory; /** Suchwort fürs Internet; `null`, wo nur ein Dienst oder kein Name dasteht. */ search: string | null }

const known = (p: Payment): boolean => !!p.shop && !p.shop.service && !p.shop.key.startsWith('payment:');
export const rowKey = (p: Payment): string => (known(p) ? p.shop!.key : p.id);

/** Offene Fragen, die teuerste zuerst. `answered`: in diesem Besuch beantwortet; sie bleiben stehen, damit nichts springt. `sorted`: ebenso, was die KI gerade zugeordnet hat. */
export function unclearRows(payments: Payment[], accounts: AccountNames, answered: ReadonlySet<string> = new Set(), sorted = false): UnclearRow[] {
  const groups = new Map<string, Payment[]>();
  for (const p of payments) {
    if (p.amount >= 0) continue;
    const key = rowKey(p);
    if (p.category === 'Unknown' || answered.has(key) || (sorted && p.basis === 'Ai')) groups.set(key, [...(groups.get(key) ?? []), p]);
  }
  return [...groups].map(([key, list]) => {
    const last = list.reduce((a, b) => (b.day > a.day ? b : a));
    const all = known(last);
    const when = list.length === 1 ? formatDay(last.day) : `${list.length} Zahlungen, zuletzt am ${formatDay(last.day)}`;
    const detail = detailOf(last, accounts);
    return { key, payment: last, all, name: titleOf(last), note: detail ? `${when} · ${detail}` : when, spent: -list.reduce((s, p) => s + p.amount, 0), category: last.category, search: all ? last.shop!.name : null };
  }).sort((a, b) => b.spent - a.spent || a.key.localeCompare(b.key));
}

export const anyUnclear = (payments: Payment[]): boolean => payments.some((p) => p.category === 'Unknown' && p.amount < 0);

export const totalText = (rows: UnclearRow[]): string => exactEur(rows.reduce((s, r) => s + r.spent, 0));
