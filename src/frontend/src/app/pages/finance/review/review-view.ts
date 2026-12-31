import { Payment, PaymentCategory, RegularPayment, SpendingView } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';
import { isCovered } from '../../wealth/cash-flow/flow-topics';
import { RHYTHMS } from '../regular/regular-view';
import { CATEGORIES, CategoryInfo, NOT_SPENT, isKept, isUnusual, isWhole, totalOf, usualOf } from '../spending-view';

/** Kategorie, die deutlich vom Üblichen abwich. `main`: Zahlung, die den größten Teil ausmacht; `payments`: alle dieses Monats, die größten zuerst. */
export interface ReviewChange extends CategoryInfo { change: number; usual: number; main: Payment | null; payments: Payment[] }
export interface ReviewNews { id: string; icon: string; text: string }
export interface Review {
  month: string; income: number; spent: number; left: number; /** Davon zur Seite gelegt. */ saved: number;
  /** Üblich übrig; `null`, solange weniger als drei volle Monate davor liegen. */
  usualLeft: number | null;
  changes: ReviewChange[]; contracts: ReviewNews[]; largest: Payment[];
}

const [MOST_CHANGES, LARGEST] = [4, 3];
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
    if (within(r.first) && view.bankSince && Date.parse(r.first) - Date.parse(view.bankSince) > CYCLE[r.rhythm] * DAY_MS) return [{ id: r.id, icon: 'fiber_new', text: `Neu: ${r.merchant}, ${cost} ${RHYTHMS[r.rhythm]}` }];
    if (r.ended && within(r.next)) return [{ id: r.id, icon: 'event_busy', text: `Nicht mehr abgebucht: ${r.merchant}, bisher ${cost} ${RHYTHMS[r.rhythm]}` }];
    return r.step && within(r.step.since) ? [{ id: r.id, icon: r.step.to > r.step.from ? 'trending_up' : 'trending_down', text: `${r.merchant} kostet jetzt ${formatEur(r.step.to)} statt ${formatEur(r.step.from)}` }] : [];
  });
  // Miete und Strom sind jeden Monat groß und sagen nichts Neues.
  const usualNames = new Set(contracts.map((r) => r.merchant));
  const spent = totalOf(m);
  return { month, income: m.income, spent, left: m.income - spent, saved: m.saved ?? 0, usualLeft: usualOf(view, month, (x) => x.income - totalOf(x)), changes, contracts: news, largest: paid.filter((p) => !usualNames.has(p.merchant ?? '')).slice(0, LARGEST) };
}
