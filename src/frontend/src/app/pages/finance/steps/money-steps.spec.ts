import { BudgetView, MoneyStep } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { MoneySteps } from './money-steps';
import { earlySaving, stepsOf } from './money-steps-view';

const step = (kind: MoneyStep['kind'], extra: Partial<MoneyStep> = {}): MoneyStep => ({ kind, name: null, missing: 500, perMonth: 250, from: '2026-12-01', doneFrom: '2027-02-01', late: false, goalId: null, rate: null, ...extra });
const STEPS = [
  step('Cushion', { missing: 0, from: null, doneFrom: null, perMonth: 0 }), step('Debt', { name: 'Autokredit', rate: 7.9 }), step('DatedGoal', { name: 'Reise', late: true, from: '2027-02-01' }),
  step('Goal', { name: 'Rad', from: null, doneFrom: null }), step('Invest', { missing: null, from: '2027-05-01', doneFrom: null, perMonth: 489 }),
];

describe('Wohin mit dem freien Geld', () => {
  it('unterscheidet erledigt, jetzt und später', () => {
    const rows = stepsOf(STEPS, '2026-12-29');
    expect(rows.map((r) => [r.state, r.title, r.value, r.note])).toEqual([
      ['done', 'Ein Monat Polster', 'Erledigt', null], ['now', 'Autokredit tilgen', '250 € im Monat', 'geschafft im Februar 2027'], ['later', 'Reise', 'ab Februar 2027', 'Bis zum Termin reicht es so nicht'],
      ['later', 'Rad', 'noch nicht dran', null], ['later', 'Langfristig anlegen', 'ab Mai 2027', 'dann 489 € im Monat'],
    ]);
    expect(rows[1].why).toContain('7,9 % Zinsen');
  });

  it('weist nur dann auf laufende Sparpläne hin, wenn früheres offen ist', () => {
    const rows = stepsOf(STEPS, '2026-12-29');
    expect(earlySaving({ saving: 300 } as BudgetView, rows)).toContain('zuerst hier hinein: Autokredit tilgen');
    expect(earlySaving({ saving: 0 } as BudgetView, rows)).toBeNull();
    expect(earlySaving({ saving: 300 } as BudgetView, stepsOf([step('Invest', { missing: null })], '2026-12-29'))).toBeNull();
  });

  it('zeigt die Schritte der Reihe nach', async () => {
    const { create } = setup(MoneySteps);
    const fixture = create();
    fixture.componentRef.setInput('view', { free: 1_250, saving: 0, steps: STEPS } as unknown as BudgetView);
    await fixture.whenStable();
    expect(text(fixture, 'money-steps')).toContain('Wohin mit 1.250 € im Monat?');
    expect(el(fixture, 'step-Cushion')!.className).toBe('done');
    expect(el(fixture, 'step-early')).toBeNull();
  });
});
