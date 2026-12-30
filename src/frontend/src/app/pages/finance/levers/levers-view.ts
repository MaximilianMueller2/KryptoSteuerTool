import { AcceptedIdea, Idea, IdeaKind, IdeasView } from '../../../core/api/finance-api';
import { acceptedTitle, habitIcon, titleOf } from '../ideas/ideas-view';

/** `perMonth`: so viel bliebe im Monat mehr übrig; `how`: was dafür anders wäre. `habit`: Kennung einer eigenen Angabe; `planned`: schon vorgenommen, in den Zahlungen aber noch nicht zu sehen. */
export interface Lever { id: string; icon: string; name: string; how: string; perMonth: number; habit: string | null; planned: boolean }

/** Gewohnheiten zählen halb: Ganz verzichten will kaum jemand, und die Hälfte ist ein ehrlicher Anfang. */
const HOW: Partial<Record<AcceptedIdea['kind'], { icon: string; part: number; how: string }>> = {
  Habit: { icon: 'local_cafe', part: 0.5, how: 'halb so viel' }, OwnHabit: { icon: 'edit_note', part: 0.5, how: 'halb so viel' },
  Rise: { icon: 'trending_up', part: 1, how: 'wieder wie vor dem Anstieg' }, Cheaper: { icon: 'calendar_month', part: 1, how: 'so wie in deinen günstigen Monaten' },
  Subscription: { icon: 'subscriptions', part: 1, how: 'ohne dieses Abo' }, BankFees: { icon: 'account_balance', part: 1, how: 'ohne Gebühren' },
} satisfies Partial<Record<IdeaKind, unknown>>;
const OWN = 'idea:own:';
/** So lange braucht es, bis sich etwas in den Zahlungen zeigt; danach steckt es in der Rechnung ohne Änderung. */
const FRESH_MS = 90 * 86_400_000;

/** @param today Tag in der Form JJJJ-MM-TT. */
export function leversOf(ideas: IdeasView, today = new Date().toISOString().slice(0, 10)): Lever[] {
  const make = (i: Pick<Idea, 'id' | 'kind' | 'gain'> | AcceptedIdea, name: string, planned: boolean): Lever[] => {
    const rule = HOW[i.kind];
    if (!rule || !i.gain) return [];
    return [{ id: i.id, icon: i.kind === 'Habit' ? habitIcon(i.id) : rule.icon, name, how: rule.how, perMonth: (i.gain / 12) * rule.part, habit: !planned && i.id.startsWith(OWN) ? i.id.slice(OWN.length) : null, planned }];
  };
  const fresh = (a: AcceptedIdea) => a.outcome !== 'Saved' && a.outcome !== 'Unknown' && Date.parse(today) - Date.parse(a.on) < FRESH_MS;
  return [
    ...ideas.accepted.filter(fresh).flatMap((a) => make(a, acceptedTitle(a), true)),
    ...ideas.open.flatMap((i) => make(i, i.kind === 'Subscription' && i.name ? i.name : titleOf(i), false)),
  ].sort((a, b) => Number(b.planned) - Number(a.planned) || b.perMonth - a.perMonth);
}

export type Pace = 'day' | 'week' | 'month';
const PER_MONTH: Record<Pace, number> = { day: 365 / 12, week: 365 / 7 / 12, month: 1 };
export const perMonth = (amount: number, pace: Pace): number => Math.round(amount * PER_MONTH[pace] * 100) / 100;
