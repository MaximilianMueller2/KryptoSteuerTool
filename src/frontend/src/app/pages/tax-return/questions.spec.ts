import { ReturnInputs, TaxReturnView } from '../../core/api/models';
import { CHAPTERS, Situation, answerOf, knownFrom, progressOf, shortAnswer, stepsFor } from './questions';

const situation = (inputs: ReturnInputs = {}, over: Partial<Situation> = {}): Situation => ({
  view: { wages: { values: {} } } as unknown as TaxReturnView, inputs, areas: new Set(['Employment', 'Expenses']), profile: {}, ...over,
});
const ids = (c: Situation, known: ReadonlySet<string> = new Set()) => stepsFor(c, known).map((s) => s.question.id);
const question = (id: string) => CHAPTERS.flatMap((c) => c.questions).find((q) => q.id === id)!;

describe('Fragen zur Steuererklärung', () => {
  it('fragt nur, was zur Person passt', () => {
    expect(ids(situation())).toContain('commute');
    expect(ids(situation())).not.toContain('crypto');
    const coins = ids(situation({}, { areas: new Set(['CryptoSpot', 'Expenses']) }));
    expect(coins).toEqual(expect.arrayContaining(['crypto', 'losscarry']));
    expect(coins).not.toContain('wages');
    expect(ids(situation({}, { profile: { religion: 'EV' } }))).toContain('churchtax');
    expect(ids(situation({}, { profile: { religion: 'VD' } }))).not.toContain('churchtax');
  });

  it('fragt nicht nach dem, was schon im Profil steht, behält aber gerade Beantwortetes', () => {
    const known = knownFrom({ taxId: '86095742719', firstName: 'Alex' });
    expect(ids(situation(), known)).not.toContain('taxid');
    expect(ids(situation(), known)).toContain('person');
    expect(ids(situation({ answers: { taxid: 'done' } }), known)).toContain('taxid');
  });

  it('nimmt schon eingetragene Beträge als Antwort', () => {
    expect(answerOf(question('donations'), situation({ donations: 50 }))).toBe('yes');
    expect(answerOf(question('donations'), situation())).toBeNull();
    const slip = situation({}, { view: { wages: { values: { GrossWage: 9000 } } } as unknown as TaxReturnView });
    expect(answerOf(question('wages'), slip)).toBe('done');
    // Ohne Betrag ist der Lohn nie erledigt, auch wenn jemand „Weiter“ gedrückt hat.
    expect(answerOf(question('wages'), situation({ answers: { wages: 'done' } }))).toBeNull();
  });

  it('merkt ein Ja mit halben Angaben vor', () => {
    expect(answerOf(question('commute'), situation({ commuteDays: 138, answers: { commute: 'yes' } }))).toBe('later');
    expect(answerOf(question('commute'), situation({ commuteDays: 138, commuteKilometres: 12, answers: { commute: 'yes' } }))).toBe('yes');
  });

  it('zählt Vorgemerktes nicht als beantwortet', () => {
    const c = situation({ answers: { donations: 'no', medical: 'later' } });
    const steps = stepsFor(c, new Set()).filter((s) => ['donations', 'medical'].includes(s.question.id));
    expect(progressOf(steps, c)).toBe(50);
  });

  it('nennt die Antwort in Kurzform', () => {
    expect(shortAnswer(question('commute'), situation({ commuteKilometres: 25, commuteDays: 220, answers: { commute: 'yes' } }))).toBe('25 km, 220 Tage');
    expect(shortAnswer(question('income'), situation({ otherIncomeKinds: ['Minijob'], answers: { income: 'done' } }))).toBe('2 ausgewählt');
    expect(shortAnswer(question('donations'), situation({ answers: { donations: 'no' } }))).toBe('Nein');
    expect(shortAnswer(question('medical'), situation({ answers: { medical: 'later' } }))).toBe('Für später');
  });

  it('hat eindeutige Kennungen und zu jeder Ja-Nein-Frage ein Feld', () => {
    const all = CHAPTERS.flatMap((c) => c.questions);
    expect(new Set(all.map((q) => q.id)).size).toBe(all.length);
    expect(all.filter((q) => q.kind === 'yesno' && !q.fields?.length)).toEqual([]);
  });
});
