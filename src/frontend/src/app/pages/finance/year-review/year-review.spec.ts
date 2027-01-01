import { PaymentCategory, SpendingMonth, SpendingView } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { pathOf } from '../plan-path/plan-path-view';
import { YearReviewPanel } from './year-review';
import { yearFigures, yearHeadline, yearReviewOf, yearsOf } from './year-view';

const month = (m: string, income: number, spent: Partial<Record<PaymentCategory, number>>): SpendingMonth => ({ month: `${m}-01`, income, spent });
const two = (n: number): string => String(n).padStart(2, '0');
/** September 2024 bis Mai 2026; der erste und der laufende Monat zählen nie. 2025 kostet jeder Monat 1.000 €, im Dezember 1.800 €. */
const MONTHS: SpendingMonth[] = [
  ...[9, 10, 11, 12].map((m) => month(`2024-${two(m)}`, 2000, { Housing: 900 })),
  ...Array.from({ length: 12 }, (_, i) => month(`2025-${two(i + 1)}`, 2000, i === 11 ? { Housing: 900, Gifts: 900 } : { Housing: 900, Groceries: 100 })),
  ...[1, 2, 3, 4, 5].map((m) => month(`2026-${two(m)}`, 2000, { Housing: 900, Groceries: 300 })),
];
const view = (over: Partial<SpendingView> = {}): SpendingView => ({ months: MONTHS, payments: [], knownUntil: '2026-05-10', bankSince: '2024-08-01', withoutValue: 0, regular: [], doubles: [], dismissed: [], ...over });

describe('Jahresrückblick', () => {
  it('zählt nur volle Monate und fasst sie je Jahr zusammen', () => {
    expect(yearsOf(view()).map((y) => [y.year, y.months.length, y.income, y.spent, y.left])).toEqual([['2024', 3, 6000, 2700, 3300], ['2025', 12, 24000, 12800, 11200], ['2026', 4, 8000, 4800, 3200]]);
  });

  it('vergleicht ein angefangenes Jahr nur mit denselben Monaten des Vorjahrs', () => {
    const r = yearReviewOf(yearsOf(view()), '2026');
    // Januar bis April: 4.800 € statt 4.000 €. Der teure Dezember 2025 zählt nicht mit.
    expect([r.compared!.before.spent, r.compared!.now.spent, r.compared!.all]).toEqual([4000, 4800, true]);
    expect(r.categories.map((c) => [c.id, c.total, c.perMonth, c.change])).toEqual([['Housing', 3600, 900, null], ['Groceries', 1200, 300, 800]]);
    expect(yearHeadline(r)).toEqual({ main: 'In 4 vollen Monaten 2026 sind 3.200 € übrig geblieben.', why: 'Am stärksten verändert hat sich „Lebensmittel“: 800 € mehr als 2025.' });
    expect(yearFigures(r).map((f) => [f.value, f.average, f.compare, f.tone])).toEqual([
      ['8.000 €', 'im Schnitt 2.000 € im Monat', 'wie 2025', ''], ['4.800 €', 'im Schnitt 1.200 € im Monat', '+800 € gegenüber 2025', 'down'], ['3.200 €', 'im Schnitt 800 € im Monat', '−800 € gegenüber 2025', 'down'],
    ]);
  });

  it('stellt nicht Zugeordnetes ans Ende und macht daraus keine Veränderung', () => {
    const months = MONTHS.map((m) => (m.month.startsWith('2026') ? { ...m, spent: { ...m.spent, Unknown: 1500 } } : m));
    const r = yearReviewOf(yearsOf(view({ months })), '2026');
    expect(r.categories.map((c) => c.id)).toEqual(['Housing', 'Groceries', 'Unknown']);
    expect([r.categories[2].change, yearHeadline(r).why]).toEqual([null, 'Am stärksten verändert hat sich „Lebensmittel“: 800 € mehr als 2025.']);
  });

  it('nennt ohne genug gleiche Monate keinen Vergleich', () => {
    const r = yearReviewOf(yearsOf(view()), '2024');
    expect([r.compared, r.categories[0].change, yearHeadline(r).why, yearFigures(r)[0].compare]).toEqual([null, null, null, '']);
  });

  it('zeigt das neueste Jahr, blättert zurück und behält die Wahl bei neuen Daten', async () => {
    const fixture = setup(YearReviewPanel).create();
    fixture.componentRef.setInput('view', view());
    await fixture.whenStable();
    expect([text(fixture, 'year-name'), (el(fixture, 'year-newer') as HTMLButtonElement).disabled]).toEqual(['2026', true]);
    expect(text(fixture, 'year-cat-Groceries')).toContain('800 € mehr als 2025');
    el(fixture, 'year-older')!.click();
    await fixture.whenStable();
    fixture.componentRef.setInput('view', view());
    await fixture.whenStable();
    expect(text(fixture, 'year-name')).toBe('2025');
    expect(text(fixture, 'year-ends')).toMatch(/Schwächster Monat: Dezember, 200 €/);
    expect(text(fixture, 'year-table')).toMatch(/2024.*2025.*2026/);
  });
});

describe('So arbeitest du mit dem Finanzplan', () => {
  it('nennt je Schritt Frage, Zahl und Ziel', () => {
    const steps = pathOf(view(), null);
    expect(steps.map((s) => [s.view, s.value])).toEqual([['ausgaben', '1.200 €'], ['sparen', null], ['monat', '800 €']]);
    expect(steps[0].note).toBe('im April 2026 ausgegeben, am meisten für „Wohnen und Garten“');
    expect(steps[2].note).toContain('blieben im April 2026');
  });

  it('erfindet ohne vollen Monat keine Zahl', () => {
    expect(pathOf(view({ bankSince: '2026-05-05' }), null).map((s) => s.value)).toEqual([null, null, null]);
  });
});
