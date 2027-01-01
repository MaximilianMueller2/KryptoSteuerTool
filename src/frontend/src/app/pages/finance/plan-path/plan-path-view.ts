import { IdeasView, SpendingView } from '../../../core/api/finance-api';
import { euros, monthOf } from '../budget/budget-view';
import { leversOf } from '../ideas/levers-view';
import { reviewable } from '../review/review-view';
import { CATEGORIES, NOT_SPENT, totalOf } from '../spending-view';

/** Ein Schritt der Arbeit mit dem Finanzplan: was er beantwortet, die eine Zahl dazu und wohin er führt. */
export interface PathStep { view: string; verb: string; question: string; value: string | null; note: string }

/** Ansehen, ändern, nachsehen: So arbeitet man mit dem Plan. Die Zahlen sind nur ein Vorgeschmack, ausgewertet wird auf den Seiten dahinter. */
export function pathOf(view: SpendingView, ideas: IdeasView | null): PathStep[] {
  const month = reviewable(view).at(-1);
  const last = view.months.find((m) => m.month === month) ?? null;
  const levers = ideas ? leversOf(ideas) : [];
  const gain = levers.reduce((s, l) => s + l.perMonth, 0) * 12;
  const left = last ? last.income - totalOf(last) : 0;
  const most = last && CATEGORIES.filter((c) => !NOT_SPENT.includes(c.id) && c.id !== 'Unknown').reduce((a, b) => ((last.spent[b.id] ?? 0) > (last.spent[a.id] ?? 0) ? b : a));
  const when = last && monthOf(last.month);
  return [
    { view: 'ausgaben', verb: 'Ansehen', question: 'Wohin geht mein Geld?', value: last && euros(totalOf(last)), note: last ? `im ${when} ausgegeben${(last.spent[most!.id] ?? 0) > 0 ? `, am meisten für „${most!.label}“` : ''}` : 'Jede Zahlung, nach Kategorien geordnet' },
    { view: 'sparen', verb: 'Ändern', question: 'Wo kann ich weniger ausgeben?', value: levers.length ? euros(gain) : null, note: levers.length ? `im Jahr könnten ${levers.length === 1 ? 'mit einem Vorschlag' : `mit ${levers.length} Vorschlägen`} mehr übrig bleiben` : 'Gerade gibt es keinen neuen Vorschlag' },
    { view: 'monat', verb: 'Nachsehen', question: 'Hat es etwas gebracht?', value: last && euros(Math.abs(left)), note: last ? `${left < 0 ? 'fehlten' : 'blieben'} im ${when}. Monatsbericht und Jahresrückblick` : 'Monatsbericht und Jahresrückblick nach dem ersten vollen Monat' },
  ];
}
