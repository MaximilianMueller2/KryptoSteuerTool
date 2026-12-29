import { BudgetView, LiquidityMonth } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { Planning } from './planning';
import { Change, answerOf, daily, dearest, earliest, effectOf, verdictOf } from './planning-view';

const DAYS = ['2026-12-31', '2027-01-31', '2027-02-28', '2027-03-31', '2027-04-30', '2027-05-31', '2027-06-30', '2027-07-31', '2027-08-31', '2027-09-30', '2027-10-31', '2027-11-30', '2027-12-31'];
/** 5.000 € heute, 200 € mehr im Monat, Spanne wächst um 100 € je Monat. */
const months: LiquidityMonth[] = DAYS.map((day, i) => ({ day, expected: 5000 + 200 * i, low: 5000 + 100 * i, high: 5000 + 300 * i, due: i === 11 ? 1330 : 850 }));
const view = (extra: Partial<BudgetView['outlook']> = {}): BudgetView => ({
  months: 12, from: '2025-12-01', to: '2026-11-01', readyFrom: null, income: 2600, incomeStated: false, measuredIncome: 2600, fixed: 850, everyday: 1500, rare: 50, costs: 2400, free: 200, saving: 0, reserveMonths: 1,
  reserve: { cash: 5000, forGoals: 600, available: 4400, months: 1.8, targetMonths: 1, target: 2400, missing: 0 }, goals: [], refreshing: false, steps: [], outlook: { today: '2026-12-29', cash: 5000, months, checks: { count: 8, hits: 7 }, ...extra },
});
const change = (kind: Change['kind'], amount: number, from: string, long: number | null = null): Change => ({ kind, amount, from, months: long });

describe('Was wäre wenn', () => {
  it('rechnet einmalige und laufende Änderungen ab ihrem Monat', () => {
    expect(DAYS.slice(0, 4).map((d) => effectOf(change('once', 900, '2027-02'), d))).toEqual([0, 0, -900, -900]);
    expect(DAYS.slice(0, 5).map((d) => effectOf(change('monthly', 100, '2027-01', 2), d))).toEqual([0, -100, -200, -200, -200]);
    expect(effectOf(change('less', 50, '2026-12'), DAYS[2])).toBe(-150);
    expect(effectOf(change('more', 50, '2026-12'), DAYS[2])).toBe(150);
  });

  it('unterscheidet passt, kostet Reserve, knapp und reicht nicht', () => {
    const at = (by: number) => verdictOf(months.map((m) => ({ ...m, expected: m.expected + by, low: m.low + by })), 3000);
    expect([0, -2500, -5000, -5100].map((v) => at(v).level)).toEqual(['yes', 'reserve', 'reserve', 'no']);
    expect(verdictOf([{ ...months[0], expected: 500, low: -10 }], 0).level).toBe('risky');
  });

  it('nennt den ersten Monat, in dem ein Kauf passt', () => {
    expect(earliest(months, [], 2000, 3000)).toBe('2026-12-31');
    expect(earliest(months, [], 2500, 3000)).toBe('2027-03-31');
    expect(earliest(months, [], 9000, 3000)).toBeNull();
    const buy = change('once', 2500, '2026-12');
    expect(answerOf(view(), [buy], buy)).toEqual({ level: 'reserve', title: 'Geht, kostet aber Reserve', text: 'Im Dezember 2026 hättest du etwa 2.500 € und damit 500 € weniger, als du für Reserve und Ziele behalten willst. Ab März 2027 passt es.' });
    const big = change('once', 9000, '2026-12');
    expect(answerOf(view(), [big], big).text).toContain('In den nächsten zwölf Monaten passt es nicht.');
  });

  it('sagt, wenn es auch ohne die Änderung schon so ist', () => {
    const poor = view({ months: months.map((m) => ({ ...m, expected: 1000, low: 900 })) });
    const buy = change('once', 50, '2026-12');
    expect(answerOf(poor, [buy], buy).text).toContain('Zu wenig wäre es zeitweise auch ohne deine Änderung. In den nächsten zwölf Monaten passt es nicht.');
  });

  it('verbindet die Monatsenden Tag für Tag und findet den teuersten Monat', () => {
    const values = daily(view().outlook!, months, (m) => m.expected);
    expect(values.length).toBe(368);
    expect([values[0], values[2], values[33]]).toEqual([5000, 5000, 5200]);
    expect(dearest(view().outlook!)).toEqual({ day: '2027-11-30', due: 1330, usual: 850 });
    expect(dearest(view({ months: months.map((m) => ({ ...m, due: 850 })) }).outlook!)).toBeNull();
  });

  it('antwortet beim Tippen; Eingaben überstehen neue Daten und lassen sich sammeln', async () => {
    const fixture = setup(Planning).create();
    fixture.componentRef.setInput('view', view());
    await fixture.whenStable();
    expect(text(fixture, 'planning-end')).toContain('im Dezember 2027 etwa 7.400 €, in acht von zehn Fällen zwischen 6.200 € und 8.600 €');
    expect(el(fixture, 'planning-doubt')).toBeNull();
    const amount = el(fixture, 'planning-amount') as HTMLInputElement;
    amount.value = '1.000';
    amount.dispatchEvent(new Event('input'));
    fixture.componentRef.setInput('view', view());
    await fixture.whenStable();
    expect(text(fixture, 'answer')).toContain('Das passt');
    // Ohne eigene Stufe gibt es keinen Vergleich mit dem Anlegen.
    expect(el(fixture, 'planning-instead')).toBeNull();
    fixture.componentRef.setInput('mixes', { from: '2000-07-01', to: '2026-11-01', months: 316, mixes: [{ level: 'Balanced', growth: 0.05, swing: 0.058 }] });
    fixture.componentRef.setInput('level', 'Balanced');
    await fixture.whenStable();
    expect(text(fixture, 'planning-instead')).toContain('in deiner Stufe „Ausgewogen“ würden daraus in zehn Jahren üblicherweise etwa 1.600 €');
    (el(fixture, 'planning-keep') as HTMLElement).click();
    await fixture.whenStable();
    expect(text(fixture, 'planning-kept')).toContain('1.000 € im Dezember 2026 ausgeben');
    (el(fixture, 'kind-less') as HTMLElement).click();
    amount.value = '1.500';
    amount.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(text(fixture, 'answer')).toContain('Reicht nicht');
    (el(fixture, 'planning-drop') as HTMLElement).click();
    await fixture.whenStable();
    expect(el(fixture, 'planning-kept')).toBeNull();
    fixture.componentRef.setInput('view', view({ checks: { count: 8, hits: 3 } }));
    await fixture.whenStable();
    expect(text(fixture, 'planning-doubt')).toContain('Nur 3 von 8');
  });
});
