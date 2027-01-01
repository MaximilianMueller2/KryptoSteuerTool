import { PaymentCategory, SpendingMonth, SpendingView } from '../../../core/api/finance-api';
import { totalOf } from '../spending-view';

export interface Shares { /** Bezug: Einkommen, sonst die Ausgaben. */ ofIncome: boolean; /** Anteil einer Kategorie, 0,2 = 20 %. */ of: (id: PaymentCategory) => number; /** Volle Monate, aus denen gerechnet ist. */ months: number }

/** Anteile am Einkommen. Es zählen nur Monate mit bekanntem Einkommen; gibt es keinen, stehen die Anteile an den Ausgaben. */
export function sharesOf(view: SpendingView, chosen: SpendingMonth[]): Shares | null {
  const incomes = new Map((view.saving?.months ?? []).filter((m) => m.income > 0).map((m) => [m.month, m.income]));
  const now = view.saving?.now?.end;
  // Der laufende Monat hat noch nicht alles ausgegeben und verfälschte jeden Schnitt.
  if (now && chosen.length === 1) incomes.set(now.month, now.income);
  const known = chosen.filter((m) => incomes.has(m.month));
  const months = known.length ? known : chosen;
  const sum = (value: (m: SpendingMonth) => number) => months.reduce((s, m) => s + value(m), 0);
  const base = known.length ? sum((m) => incomes.get(m.month)!) : sum(totalOf);
  return base <= 0 ? null : { ofIncome: known.length > 0, of: (id) => sum((m) => m.spent[id] ?? 0) / base, months: months.length };
}

/** „12 %“; Kleines verschwindet nicht als „0 %“. */
export const shareText = (v: number): string => (v > 0 && v < 0.01 ? 'unter 1 %' : `${(Math.round(v * 100) || 0).toString().replace('-', '−')} %`);
