import { Payment, PaymentCategory } from '../../../core/api/finance-api';
import { formatDay } from '../../../core/charts/scales';
import { AccountNames, detailOf, exactEur, titleOf } from '../spending-view';

/** Eine Frage: alle Zahlungen an einen Laden, eine Reihe gleicher Beträge an einen Menschen oder eine einzelne Zahlung. */
export interface UnclearRow {
  key: string; payment: Payment; /** Gilt für alle Zahlungen dort, auch künftige. */ all: boolean; /** Gilt für diesen Betrag an diesen Menschen. */ same: boolean;
  name: string; note: string; spent: number; category: PaymentCategory; /** Suchwort fürs Internet; `null` bei Menschen und wo nur ein Dienst oder kein Name dasteht. */ search: string | null;
  /** Jede Zahlung hinter der Summe, neueste zuerst; leer bei einer einzigen. */ parts: { id: string; day: string; amount: string; detail: string }[];
}

const known = (p: Payment): boolean => !!p.shop && !p.shop.service && !p.shop.key.startsWith('payment:');
export const rowKey = (p: Payment): string => (!known(p) || (p.private && !p.series) ? p.id : p.private ? `${p.shop!.key}=${Math.abs(p.amount).toFixed(2)}` : p.shop!.key);

function rowsOf(payments: Payment[], accounts: AccountNames, wanted: (p: Payment, key: string) => boolean): UnclearRow[] {
  const groups = new Map<string, Payment[]>();
  for (const p of payments) {
    if (p.amount >= 0) continue;
    const key = rowKey(p);
    if (wanted(p, key)) groups.set(key, [...(groups.get(key) ?? []), p]);
  }
  return [...groups].map(([key, unsorted]) => {
    const list = [...unsorted].sort((a, b) => b.day.localeCompare(a.day));
    const [last] = list;
    const details = new Set(list.map((p) => detailOf(p, accounts)));
    const when = list.length === 1 ? formatDay(last.day) : `${list.length} Zahlungen zusammen, zuletzt am ${formatDay(last.day)}`;
    // Der Zweck einer Zahlung erklärt nicht die Summe aller; verschiedene stehen einzeln in der Liste.
    const detail = details.size === 1 ? [...details][0] : '';
    const shop = known(last) && !last.private;
    return {
      key, payment: last, all: shop, same: !!last.private && !!last.series, name: titleOf(last), note: detail ? `${when} · ${detail}` : when, spent: -list.reduce((s, p) => s + p.amount, 0), category: last.category,
      search: shop ? last.shop!.name : null, parts: list.length === 1 ? [] : list.map((p) => ({ id: p.id, day: formatDay(p.day), amount: exactEur(-p.amount), detail: detailOf(p, accounts) })),
    };
  }).sort((a, b) => b.spent - a.spent || a.key.localeCompare(b.key));
}

/** Offene Fragen, die teuerste zuerst. `answered`: in diesem Besuch beantwortet; sie bleiben stehen, damit nichts springt. `sorted`: ebenso, was die KI gerade zugeordnet hat. */
export const unclearRows = (payments: Payment[], accounts: AccountNames, answered: ReadonlySet<string> = new Set(), sorted = false): UnclearRow[] =>
  rowsOf(payments, accounts, (p, key) => p.category === 'Unknown' || answered.has(key) || (sorted && p.basis === 'Ai'));

/** Was die App selbst eingeschätzt hat, das Teuerste zuerst; `answered` steht schon oben. */
export const guessedRows = (payments: Payment[], accounts: AccountNames, answered: ReadonlySet<string> = new Set()): UnclearRow[] => rowsOf(payments, accounts, (p, key) => p.basis === 'Likely' && !answered.has(key));

export const anyUnclear = (payments: Payment[]): boolean => payments.some((p) => p.category === 'Unknown' && p.amount < 0);

export const totalText = (rows: UnclearRow[]): string => exactEur(rows.reduce((s, r) => s + r.spent, 0));
