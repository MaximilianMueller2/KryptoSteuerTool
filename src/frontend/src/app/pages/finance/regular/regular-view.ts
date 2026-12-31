import { DoublePayment, RegularPayment, Rhythm, SpendingView } from '../../../core/api/finance-api';
import { isKept } from '../spending-view';

export const RHYTHMS: Record<Rhythm, string> = { Weekly: 'wöchentlich', TwoWeekly: 'alle zwei Wochen', FourWeekly: 'alle vier Wochen', Monthly: 'monatlich', TwoMonthly: 'alle zwei Monate', Quarterly: 'alle drei Monate', HalfYearly: 'halbjährlich', Yearly: 'jährlich' };
export const regularKey = (r: RegularPayment): string => `regular:${r.id}`;
/** Gilt nur für diese eine Erhöhung; die nächste meldet sich wieder. */
export const raisedKey = (r: RegularPayment): string => `raised:${r.id}:${r.step?.since}`;
export const doubleKey = (d: DoublePayment): string => `double:${d.id}`;

/** So lange gilt eine Preisänderung als neu. */
const NEW_DAYS = 120;
const [SOON_DAYS, DAY_MS] = [14, 86_400_000];
const plus = (day: string, days: number): string => new Date(Date.parse(day) + days * DAY_MS).toISOString().slice(0, 10);

export interface RegularView {
  /** Laufende Abos, Verträge und feste Kosten, teuerste zuerst. */
  costs: RegularPayment[]; income: RegularPayment[]; saved: RegularPayment[]; ended: RegularPayment[]; hidden: RegularPayment[];
  /** Im Monat umgerechnet, positiv. */
  perMonth: number; perYear: number;
  /** Teurer geworden; `more`: Mehrkosten im Jahr. */
  raised: { payment: RegularPayment; more: number }[];
  doubles: DoublePayment[];
  soon: { count: number; sum: number; until: string } | null;
  hints: number; any: boolean;
}

export function regularOf(view: SpendingView, today = new Date().toISOString().slice(0, 10)): RegularView {
  const gone = new Set(view.dismissed);
  const shown = view.regular.filter((r) => !gone.has(regularKey(r)));
  const running = shown.filter((r) => !r.ended);
  const costs = running.filter((r) => r.amount < 0 && !isKept(r.category));
  const perYear = costs.reduce((s, r) => s - r.perYear, 0);
  const raised = costs.filter((r) => r.step && r.step.to > r.step.from && r.step.since >= plus(today, -NEW_DAYS) && !gone.has(raisedKey(r))).map((payment) => ({ payment, more: (-payment.perYear / payment.step!.to) * (payment.step!.to - payment.step!.from) }));
  const doubles = view.doubles.filter((d) => !gone.has(doubleKey(d)));
  const next = costs.filter((r) => r.next >= today && r.next <= plus(today, SOON_DAYS));
  return {
    costs, perYear, perMonth: perYear / 12, raised, doubles, hints: raised.length + doubles.length,
    income: running.filter((r) => r.category === 'Income'), saved: running.filter((r) => isKept(r.category) && r.amount < 0),
    ended: shown.filter((r) => r.ended && r.amount < 0 && !isKept(r.category)), hidden: view.regular.filter((r) => gone.has(regularKey(r))),
    soon: next.length ? { count: next.length, sum: next.reduce((s, r) => s - r.amount, 0), until: plus(today, SOON_DAYS) } : null,
    any: view.regular.length > 0 || doubles.length > 0,
  };
}
