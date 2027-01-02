import { ReturnInputs, TaxReturnView } from '../../core/api/models';
import { adultIn, careCountsIn } from './child-age';
import { CHAPTERS, Situation, answerOf, bundleOf, knownFrom, progressOf, shortAnswer, stepsFor } from './questions';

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

  it('sammelt nur unberührte Fragen eines Kapitels, und erst ab dreien', () => {
    const c = situation({ donations: 50, answers: { household: 'later', medical: 'no' } });
    expect(bundleOf(stepsFor(c, new Set()), 'craftsmen', c).map((s) => s.question.id)).toEqual(['craftsmen', 'disability', 'care', 'burdens']);
    const few = situation({ donations: 50, answers: { household: 'later', medical: 'no', care: 'no', burdens: 'no' } });
    expect(bundleOf(stepsFor(few, new Set()), 'craftsmen', few)).toEqual([]);
    expect(bundleOf(stepsFor(c, new Set()), 'person', c)).toEqual([]);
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

  it('fragt Familie, Rente und Versicherungen nur, wenn sie passen', () => {
    expect(ids(situation())).not.toEqual(expect.arrayContaining(['singleparent']));
    expect(ids(situation())).not.toContain('pension');
    expect(ids(situation({ children: [{ otherParent: 'Elsewhere' }] }))).toContain('singleparent');
    expect(ids(situation({ children: [{ otherParent: 'Spouse' }] }, { profile: { maritalStatus: 'married' } }))).not.toContain('singleparent');
    expect(ids(situation({ otherIncomeKinds: ['Pension'], healthEmployee: 500 }))).toEqual(expect.arrayContaining(['pension', 'healthself']));
    expect(ids(situation({ healthEmployee: 500 }))).not.toContain('healthself');
    const full = { wages: { values: {} }, estimate: { provisionsRoom: 0 } } as unknown as TaxReturnView;
    expect(ids(situation({}, { view: full }))).not.toContain('insurance');
    expect(ids(situation({ liabilityInsurance: 80 }, { view: full }))).toContain('insurance');
  });

  it('wertet Kinder, Auswahl und bloßes Ja', () => {
    const mia = { name: 'Mia', birthDate: '2018-05-04', otherParent: 'Elsewhere' as const };
    expect(answerOf(question('children'), situation({ children: [mia] }))).toBe('yes');
    expect(answerOf(question('children'), situation({ children: [mia, { otherParent: 'Elsewhere' }], answers: { children: 'yes' } }))).toBe('later');
    expect(shortAnswer(question('children'), situation({ children: [mia, { ...mia, name: 'Ben' }] }))).toBe('Mia, Ben');
    expect(shortAnswer(question('disability'), situation({ disabilityGrade: 50, disabilityMark: 'Walking' }))).toBe('Grad 50, G');
    expect(shortAnswer(question('care'), situation({ careGrade: 3 }))).toBe('Pflegegrad 3');
    expect(shortAnswer(question('savingsbonus'), situation({ savingsBonus: true }))).toBe('Ja');
    expect(answerOf(question('pension'), situation({ pensionGross: 12_000, answers: { pension: 'yes' } }))).toBe('later');
    expect(shortAnswer(question('pension'), situation({ pensionGross: 12_000, pensionStartYear: 2019 }))).toBe('12.000 €, seit 2019');
  });

  it('richtet Fragen zu einem Kind nach dem Alter wie der Server', () => {
    expect([adultIn('2007-12-01', 2025), adultIn('2007-12-02', 2025), adultIn(null, 2025)]).toEqual([true, false, false]);
    expect([careCountsIn('2011-01-02', 2025), careCountsIn('2011-01-01', 2025), careCountsIn('2026-02-01', 2025)]).toEqual([true, false, false]);
  });

  it('hat eindeutige Kennungen und zu jeder Ja-Nein-Frage ein Feld', () => {
    const all = CHAPTERS.flatMap((c) => c.questions);
    expect(new Set(all.map((q) => q.id)).size).toBe(all.length);
    expect(all.filter((q) => q.kind === 'yesno' && !q.fields?.length && !q.picks?.length && !q.flag)).toEqual([]);
  });
});
