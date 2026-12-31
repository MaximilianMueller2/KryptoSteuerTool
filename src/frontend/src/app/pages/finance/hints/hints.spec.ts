import { Hint, Idea } from '../../../core/api/finance-api';
import { hintText, queryFor } from './hint-view';

const hint = (over: Partial<Hint>): Hint => ({ id: 'x', kind: 'Due', name: 'Beispiel', amount: 412, day: '2027-01-04', likely: false, idea: null, ...over });

describe('Hinweise in Worten', () => {
  it('nennt Betrag, Tag und die Ansicht mit den Einzelheiten', () => {
    expect(hintText(hint({}))).toMatchObject({ title: 'Beispiel wird bald abgebucht', text: 'Um den 04.01.2027, etwa 412 €.', view: 'regelmaessig', urgent: false });
    expect(hintText(hint({ kind: 'Raised', amount: 36 })).text).toBe('Seit dem 04.01.2027, das sind 36,00 € mehr im Jahr.');
    expect(hintText(hint({ kind: 'GoalLate', name: 'Auto', amount: 1125, day: '2027-08-01' })).title).toBe('„Auto“ wird bis August 2027 nicht fertig');
  });

  it('führt genau zu dem Eintrag, um den es geht', () => {
    const entry = (over: Partial<Hint>) => queryFor(hintText(hint(over)));
    expect(entry({ id: 'due:KFZ BEISPIEL:2027-01-04' })).toEqual({ ansicht: 'regelmaessig', eintrag: 'regular:KFZ BEISPIEL' });
    expect(entry({ id: 'goal:g1:2027-08-01', kind: 'GoalLate' })).toEqual({ ansicht: 'ziele', eintrag: 'goal:g1' });
    expect(entry({ id: 'income:2026-11', kind: 'IncomeLow', day: '2026-11-01' })).toEqual({ ansicht: 'ausgaben', eintrag: '2026-11' });
    expect(entry({ id: 'short:2027-02', kind: 'Shortfall' })).toEqual({ ansicht: 'leisten' });
  });

  it('unterscheidet wahrscheinlich und möglich, ohne einen Betrag zu erfinden', () => {
    expect(hintText(hint({ kind: 'Shortfall', day: '2027-05-31', likely: true, amount: 30 }))).toMatchObject({ title: 'Im Mai 2027 reicht dein Geld wahrscheinlich nicht', text: 'Geht alles so weiter, fehlen am Monatsende etwa 30 €.', view: 'leisten' });
    expect(hintText(hint({ kind: 'Shortfall', day: '2027-02-28', amount: null })).text).not.toContain('€');
  });

  it('übernimmt Vorschläge mit ihrem Betrag', () => {
    const idea: Idea = { id: 'idea:allowance:2026', kind: 'TaxAllowance', name: 'Beispiel', amount: 280, gain: 263.75, year: 2026, accountId: null, count: null };
    expect(hintText(hint({ kind: 'Idea', name: null, day: null, idea }))).toMatchObject({ text: 'bis 264 € zurück.', view: 'sparen' });
  });
});
