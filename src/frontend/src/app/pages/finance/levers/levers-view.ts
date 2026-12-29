import { Idea, IdeaKind, IdeasView } from '../../../core/api/finance-api';
import { habitIcon, titleOf } from '../ideas/ideas-view';

/** `perMonth`: so viel bliebe im Monat mehr übrig; `how`: was dafür anders wäre. `habit`: Kennung einer eigenen Angabe. */
export interface Lever { id: string; icon: string; name: string; how: string; perMonth: number; habit: string | null }

/** Gewohnheiten zählen halb: Ganz verzichten will kaum jemand, und die Hälfte ist ein ehrlicher Anfang. */
const HOW: Partial<Record<IdeaKind, { icon: string; part: number; how: string }>> = {
  Habit: { icon: 'local_cafe', part: 0.5, how: 'halb so viel' }, OwnHabit: { icon: 'edit_note', part: 0.5, how: 'halb so viel' },
  Rise: { icon: 'trending_up', part: 1, how: 'wieder wie vor dem Anstieg' }, Cheaper: { icon: 'calendar_month', part: 1, how: 'so wie in deinen günstigen Monaten' },
  Subscription: { icon: 'subscriptions', part: 1, how: 'ohne dieses Abo' }, BankFees: { icon: 'account_balance', part: 1, how: 'ohne Gebühren' },
};
const OWN = 'idea:own:';

export function leversOf(ideas: IdeasView): Lever[] {
  return ideas.open.flatMap((i: Idea): Lever[] => {
    const rule = HOW[i.kind];
    if (!rule || !i.gain) return [];
    return [{ id: i.id, icon: i.kind === 'Habit' ? habitIcon(i.id) : rule.icon, name: i.kind === 'Subscription' && i.name ? i.name : titleOf(i), how: rule.how, perMonth: (i.gain / 12) * rule.part, habit: i.id.startsWith(OWN) ? i.id.slice(OWN.length) : null }];
  }).sort((a, b) => b.perMonth - a.perMonth);
}

export type Pace = 'day' | 'week' | 'month';
const PER_MONTH: Record<Pace, number> = { day: 365 / 12, week: 365 / 7 / 12, month: 1 };
export const perMonth = (amount: number, pace: Pace): number => Math.round(amount * PER_MONTH[pace] * 100) / 100;
