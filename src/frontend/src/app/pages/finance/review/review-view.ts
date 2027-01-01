import { Payment, PaymentCategory, RegularPayment, SpendingView } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';
import { isCovered } from '../../wealth/cash-flow/flow-topics';
import { changeTone, signedEur } from '../../../core/charts/change';
import { euros, noticeable } from '../budget/budget-view';
import { RHYTHMS } from '../regular/regular-view';
import { CATEGORIES, CategoryInfo, NOT_SPENT, isKept, isUnusual, isWhole, totalOf, usualOf } from '../spending-view';

/** Kategorie, die deutlich vom Üblichen abwich. `main`: Zahlung, die den größten Teil ausmacht; `payments`: alle dieses Monats, die größten zuerst. */
export interface ReviewChange extends CategoryInfo { change: number; usual: number; main: Payment | null; payments: Payment[] }
export interface ReviewNews { id: string; name: string; /** Was sich getan hat. */ what: string; value: string }
export interface Review {
  month: string; income: number; spent: number; left: number; /** Davon zur Seite gelegt. */ saved: number;
  /** Üblich übrig; `null`, solange weniger als drei volle Monate davor liegen. */
  usualLeft: number | null; usualIncome: number | null; usualSpent: number | null;
  changes: ReviewChange[]; contracts: ReviewNews[]; largest: Payment[];
}

const [MOST_CHANGES, LARGEST, YEAR] = [5, 5, 12];
const DAY_MS = 86_400_000;
/** So lange nach den ersten Umsätzen ließe sich nicht sagen, ob ein Vertrag neu ist. */
const CYCLE: Record<RegularPayment['rhythm'], number> = { Weekly: 14, TwoWeekly: 21, FourWeekly: 35, Monthly: 40, TwoMonthly: 70, Quarterly: 100, HalfYearly: 195, Yearly: 380 };

/** Monate, die ganz bekannt sind und in denen die Bank schon verbunden war, älteste zuerst. */
export const reviewable = (view: SpendingView): string[] => view.months.filter((m) => isWhole(m, view) && isCovered(m.month.slice(0, 7), view.bankSince)).map((m) => m.month);

/** Was in einem Monat zusammenkam und was anders war als sonst. */
export function reviewOf(view: SpendingView, month: string): Review {
  const m = view.months.find((x) => x.month === month)!;
  const within = (day: string) => day.startsWith(month.slice(0, 7));
  const paid = view.payments.filter((p) => within(p.day) && p.amount < 0 && !NOT_SPENT.includes(p.category)).sort((a, b) => a.amount - b.amount);
  const spentOn = (id: PaymentCategory) => m.spent[id] ?? 0;
  const changes = CATEGORIES.filter((c) => !NOT_SPENT.includes(c.id)).flatMap((c): ReviewChange[] => {
    const usual = usualOf(view, month, (x) => x.spent[c.id] ?? 0);
    if (usual === null || !isUnusual(spentOn(c.id), usual)) return [];
    const payments = paid.filter((p) => p.category === c.id);
    const [change, first] = [spentOn(c.id) - usual, payments.at(0)];
    return [{ ...c, change, usual, payments, main: change > 0 && first && -first.amount >= change / 2 ? first : null }];
  }).sort((a, b) => Math.abs(b.change) - Math.abs(a.change)).slice(0, MOST_CHANGES);

  const contracts = view.regular.filter((r) => r.amount < 0 && !isKept(r.category) && !view.dismissed.includes(`regular:${r.id}`));
  const news = contracts.flatMap((r): ReviewNews[] => {
    const cost = formatEur(-r.amount);
    if (within(r.first) && view.bankSince && Date.parse(r.first) - Date.parse(view.bankSince) > CYCLE[r.rhythm] * DAY_MS) return [{ id: r.id, name: r.merchant, what: `neu, ${RHYTHMS[r.rhythm]}`, value: cost }];
    if (r.ended && within(r.next)) return [{ id: r.id, name: r.merchant, what: `nicht mehr abgebucht, bisher ${RHYTHMS[r.rhythm]}`, value: cost }];
    return r.step && within(r.step.since) ? [{ id: r.id, name: r.merchant, what: `${r.step.to > r.step.from ? 'teurer' : 'günstiger'}, bisher ${formatEur(r.step.from)}`, value: formatEur(r.step.to) }] : [];
  });
  // Miete und Strom sind jeden Monat groß und sagen nichts Neues.
  const usualNames = new Set(contracts.map((r) => r.merchant));
  const spent = totalOf(m);
  return { month, income: m.income, spent, left: m.income - spent, saved: m.saved ?? 0, usualLeft: usualOf(view, month, (x) => x.income - totalOf(x)), usualIncome: usualOf(view, month, (x) => x.income), usualSpent: usualOf(view, month, totalOf), changes, contracts: news, largest: paid.filter((p) => !usualNames.has(p.merchant ?? '')).slice(0, LARGEST) };
}

/** Der Monat in einem Satz, dahinter was den Ausschlag gab, soweit es die Zahlen hergeben. */
export function headlineOf(r: Review): { main: string; why: string | null } {
  const what = r.left < 0 ? `Es ging ${euros(-r.left)} mehr hinaus, als hereinkam` : `${euros(r.left)} sind übrig geblieben`;
  if (r.usualLeft === null) return { main: `${what}.`, why: null };
  const diff = r.left - r.usualLeft;
  if (Math.abs(diff) < noticeable(r.usualIncome)) return { main: `${what}, so viel wie üblich.`, why: null };
  const main = r.left < 0 ? `${what}.` : `${what}, ${euros(Math.abs(diff))} ${diff > 0 ? 'mehr' : 'weniger'} als üblich.`;
  const earned = r.income - (r.usualIncome ?? r.income);
  if (earned * Math.sign(diff) >= Math.abs(diff) / 2) return { main, why: `Es kamen ${euros(Math.abs(earned))} ${earned > 0 ? 'mehr' : 'weniger'} herein als sonst.` };
  const most = r.changes.find((c) => -c.change * Math.sign(diff) >= Math.abs(diff) / 2);
  return { main, why: most ? `Den Ausschlag gab ${most.label}: ${euros(Math.abs(most.change))} ${most.change > 0 ? 'mehr' : 'weniger'} als sonst.` : null };
}

export interface ReviewFigure { id: string; label: string; value: string; compare: string; tone: 'up' | 'down' | '' }

/** Herein, hinaus, übrig, jeweils gegen das Übliche. Mehr Ausgaben sind kein Gewinn, deshalb dreht sich dort die Farbe. */
export function figuresOf(r: Review): ReviewFigure[] {
  const of = (id: string, label: string, value: number, usual: number | null, good: 1 | -1): ReviewFigure => {
    const change = usual === null ? 0 : value - usual;
    const same = Math.abs(change) < noticeable(r.usualIncome);
    return { id, label, value: euros(value), compare: usual === null ? '' : same ? 'wie üblich' : `${signedEur(Math.round(change))} zu üblich`, tone: same ? '' : changeTone(change * good) };
  };
  return [of('income', 'Eingenommen', r.income, r.usualIncome, 1), of('spent', 'Ausgegeben', r.spent, r.usualSpent, -1), of('left', r.left < 0 ? 'Fehlbetrag' : 'Übrig', r.left, r.usualLeft, 1)];
}

/** Bis zu zwölf Monate für die Säulen; der gewählte ist immer dabei. */
export function yearOf(months: string[], chosen: string): string[] {
  const from = Math.min(Math.max(0, months.length - YEAR), months.indexOf(chosen));
  return months.slice(from, from + YEAR);
}
