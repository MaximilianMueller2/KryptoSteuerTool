import { BudgetView, MoneyStep, MoneyStepKind } from '../../../core/api/finance-api';
import { euros, monthOf } from '../budget/budget-view';

export type StepState = 'done' | 'now' | 'later';
export interface StepRow { step: MoneyStep; state: StepState; title: string; why: string; value: string; note: string | null }

const TITLES: Record<MoneyStepKind, (s: MoneyStep) => string> = {
  Cushion: () => 'Ein Monat Polster', Debt: (s) => `${s.name} tilgen`, DatedGoal: (s) => s.name!, Reserve: () => 'Reserve auffüllen', Goal: (s) => s.name!, Rest: () => 'Frei für dich',
};
const WHY: Record<MoneyStepKind, (s: MoneyStep) => string> = {
  Cushion: () => 'Damit eine kaputte Waschmaschine keine neuen Schulden macht.',
  Debt: (s) => `Spart sicher ${(s.rate ?? 0).toLocaleString('de-DE')} % Zinsen im Jahr.`,
  DatedGoal: () => 'Ziel mit Termin.', Reserve: () => 'Bis zu der Reserve, die du dir wünschst.', Goal: () => 'Ziel ohne Termin.', Rest: () => 'Was dann noch übrig ist. Wofür, entscheidest du.',
};

/** @param today Tag in der Form JJJJ-MM-TT. */
export function stepsOf(steps: MoneyStep[], today = new Date().toISOString().slice(0, 10)): StepRow[] {
  return steps.map((step) => {
    const now = !!step.from && step.from.slice(0, 7) <= today.slice(0, 7);
    const state: StepState = step.missing === 0 ? 'done' : now ? 'now' : 'later';
    const value = state === 'done' ? 'Erledigt' : now ? `${euros(step.perMonth)} im Monat` : step.from ? `ab ${monthOf(step.from)}` : 'noch nicht dran';
    const note = state === 'done' ? null : step.late ? 'Bis zum Termin reicht es so nicht' : step.doneFrom ? `geschafft im ${monthOf(step.doneFrom)}` : step.from && !now ? `dann ${euros(step.perMonth)} im Monat` : null;
    return { step, state, title: TITLES[step.kind](step), why: WHY[step.kind](step), value, note };
  });
}

/** Es wird schon anderes zurückgelegt, obwohl früheres noch offen ist. */
export function earlySaving(view: BudgetView, rows: StepRow[]): string | null {
  const first = rows.find((r) => r.state === 'now');
  return view.saving > 0 && first && first.step.kind !== 'Rest' ? `${euros(view.saving)} im Monat legst du schon zur Seite. Nach dieser Reihenfolge ginge das Geld zuerst hier hinein: ${first.title}.` : null;
}
