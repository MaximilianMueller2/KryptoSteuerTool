import { SpendingMonth, SpendingView } from '../../../core/api/finance-api';
import { changeTone, signedEur } from '../../../core/charts/change';
import { euros, monthOf, noticeable } from '../budget/budget-view';
import { ReviewFigure, reviewable } from '../review/review-view';
import { CATEGORIES, CategoryInfo, NOT_SPENT, isUnusual, totalOf } from '../spending-view';

/** So viele gleiche Monate braucht es, bevor ein Vergleich mit dem Vorjahr etwas sagt. */
const LEAST = 3;

export interface YearSum { year: string; months: SpendingMonth[]; income: number; spent: number; left: number }
/** `change`: gegenüber denselben Monaten des Vorjahrs, `null` ohne Vergleich oder ohne nennenswerten Unterschied. */
export interface YearCategory extends CategoryInfo { total: number; perMonth: number; share: number; change: number | null }
export interface YearReview extends YearSum {
  /** Vorjahr, nur die Monate, die es in beiden Jahren gibt; `now` sind dieselben Monate dieses Jahres. */
  compared: { year: string; now: YearSum; before: YearSum; all: boolean } | null;
  best: { month: string; left: number }; worst: { month: string; left: number };
  categories: YearCategory[];
}

const sum = (year: string, months: SpendingMonth[]): YearSum => {
  const [income, spent] = [months.reduce((s, m) => s + m.income, 0), months.reduce((s, m) => s + totalOf(m), 0)];
  return { year, months, income, spent, left: income - spent };
};
const spentOn = (y: YearSum, id: CategoryInfo['id']): number => y.months.reduce((s, m) => s + (m.spent[id] ?? 0), 0);

/** Jahre mit vollen Monaten, ältestes zuerst. */
export function yearsOf(view: SpendingView): YearSum[] {
  const known = new Set(reviewable(view));
  const months = view.months.filter((m) => known.has(m.month));
  return [...new Set(months.map((m) => m.month.slice(0, 4)))].sort().map((year) => sum(year, months.filter((m) => m.month.startsWith(year))));
}

/** Ein Jahr im Ganzen. Verglichen werden nur gleiche Monate, sonst sähe ein halbes Jahr sparsam aus und Weihnachten verschöbe das Bild. */
export function yearReviewOf(years: YearSum[], year: string): YearReview {
  const y = years.find((x) => x.year === year)!;
  const previous = years.find((x) => +x.year === +year - 1);
  const same = y.months.filter((m) => previous?.months.some((p) => p.month.slice(5, 7) === m.month.slice(5, 7)));
  const compared = previous && same.length >= LEAST
    ? { year: previous.year, now: sum(year, same), before: sum(previous.year, previous.months.filter((p) => same.some((m) => m.month.slice(5, 7) === p.month.slice(5, 7)))), all: same.length === y.months.length }
    : null;
  const lefts = y.months.map((m) => ({ month: m.month, left: m.income - totalOf(m) }));
  const categories = CATEGORIES.filter((c) => !NOT_SPENT.includes(c.id)).flatMap((c): YearCategory[] => {
    const total = spentOn(y, c.id);
    const [now, before] = compared ? [spentOn(compared.now, c.id), spentOn(compared.before, c.id)] : [0, 0];
    // „Nicht zugeordnet“ sagt nichts darüber, wofür mehr ausgegeben wurde.
    const change = compared && c.id !== 'Unknown' && isUnusual(now, before) ? now - before : null;
    return total > 0 || change !== null ? [{ ...c, total, perMonth: total / y.months.length, share: y.spent > 0 ? Math.max(0, total) / y.spent : 0, change }] : [];
  }).sort((a, b) => +(a.id === 'Unknown') - +(b.id === 'Unknown') || b.total - a.total);
  return { ...y, compared, best: lefts.reduce((a, b) => (b.left > a.left ? b : a)), worst: lefts.reduce((a, b) => (b.left < a.left ? b : a)), categories };
}

/** Das Jahr in einem Satz. Fehlen Monate, steht dabei, wie viele es sind. */
export function yearHeadline(r: YearReview): { main: string; why: string | null } {
  const count = r.months.length;
  const when = count === 12 ? r.year : count === 1 ? `In einem vollen Monat ${r.year}` : `In ${count} vollen Monaten ${r.year}`;
  const main = r.left < 0 ? `${when} ging ${euros(-r.left)} mehr hinaus, als hereinkam.` : `${when} sind ${euros(r.left)} übrig geblieben.`;
  const top = r.categories.filter((c) => c.change !== null).sort((a, b) => Math.abs(b.change!) - Math.abs(a.change!)).at(0);
  return { main, why: top && r.compared ? `Am stärksten verändert hat sich „${top.label}“: ${euros(Math.abs(top.change!))} ${top.change! > 0 ? 'mehr' : 'weniger'} als ${r.compared.year}.` : null };
}

export interface YearFigure extends ReviewFigure { average: string }

/** Herein, hinaus, übrig; mehr Ausgaben sind kein Gewinn, deshalb dreht sich dort die Farbe. */
export function yearFigures(r: YearReview): YearFigure[] {
  const c = r.compared;
  const of = (id: string, label: string, value: number, change: number | null, good: 1 | -1): YearFigure => {
    const same = change === null || Math.abs(change) < noticeable(r.income / r.months.length);
    return { id, label, value: euros(value), average: `im Schnitt ${euros(value / r.months.length)} im Monat`, compare: change === null ? '' : same ? `wie ${c!.year}` : `${signedEur(Math.round(change))} gegenüber ${c!.year}`, tone: same ? '' : changeTone(change * good) };
  };
  return [
    of('income', 'Eingenommen', r.income, c && c.now.income - c.before.income, 1),
    of('spent', 'Ausgegeben', r.spent, c && c.now.spent - c.before.spent, -1),
    of('left', r.left < 0 ? 'Fehlbetrag' : 'Übrig', r.left, c && c.now.left - c.before.left, 1),
  ];
}

/** „Mai“ statt „Mai 2026“, das Jahr steht schon darüber. */
export const nameOf = (month: string): string => monthOf(month).split(' ')[0];
