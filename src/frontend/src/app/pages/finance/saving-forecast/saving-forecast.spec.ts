import { BudgetView, ForecastMonth, Idea, IdeasView, SavingForecast, SavingMonth, SavingView } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { SavingForecastPanel } from './saving-forecast';
import { agreedOf, groupsOf, heaviest, totalOf } from './saving-forecast-view';

const monthAt = (i: number): string => `${2026 + Math.floor((6 + i) / 12)}-${String(((6 + i) % 12) + 1).padStart(2, '0')}-01`;
const month = (i: number, left: number, due = 900): ForecastMonth => ({ month: monthAt(i), income: 2000, due, spent: 2000 - left, left, low: left - 200, high: left + 200 });
/** Zwölf Monate mit je 300 € übrig; im Januar 2027 ein Jahresbeitrag über 600 €. */
const forecast = (extra: Partial<SavingForecast> = {}): SavingForecast => ({ months: Array.from({ length: 12 }, (_, i) => (i === 6 ? month(i, -300, 1500) : month(i, 300))), basis: 7, checks: { count: 6, hits: 5 }, ...extra });
const past = (m: string, left: number): SavingMonth => ({ month: `${m}-01`, income: 2000, spent: 2000 - left, left, rate: left / 2000, target: null, level: null });
const saving = (extra: Partial<SavingView> = {}): SavingView => ({
  percent: 20, eur: null, income: 2000, usual: 0.1, limit: 1600, months: ['2025-12', '2026-01', '2026-02', '2026-03', '2026-04', '2026-05'].map((m) => past(m, 200)), fixed: 900, drift: null, savesAfter: null,
  now: { until: '2026-06-10', spent: 700, due: 100, everyday: 400, end: past('2026-06', 240), room: 0, daysLeft: 20, spentUntil: 0, before: null }, ...extra,
});
const idea = (id: string, kind: Idea['kind'], gain: number, name: string): Idea => ({ id, kind, name, amount: gain, gain, year: null, accountId: null, count: null });
const ideas = (...open: Idea[]): IdeasView => ({ open, accepted: [], hidden: [], refreshing: false });
const plan = (f: SavingForecast | null, extra: Partial<BudgetView> = {}) => ({ forecast: f, readyFrom: null, months: 7, ...extra }) as BudgetView;

describe('Sparrate voraus', () => {
  it('fasst alle zwölf Monate zusammen, auch den mit dem Jahresbeitrag', () => {
    // 11 × 300 − 300 = 3.000 € von 24.000 €; mit 100 € mehr im Monat 4.200 €.
    expect(totalOf(forecast(), 100)).toEqual({ before: 0.125, after: 0.175, left: 3000, leftAfter: 4200 });
    expect(heaviest(forecast())).toEqual({ month: '2027-01-01', due: 1500, usual: 900 });
    expect(heaviest(forecast({ months: Array.from({ length: 12 }, (_, i) => month(i, 300)) }))).toBeNull();
  });

  it('stellt Gemessenes, den laufenden Monat und die Vorhersage nebeneinander', () => {
    const six = groupsOf(forecast(), saving(), 100, 6);
    expect(six.map((g) => g.key)).toEqual(['2026-01', '2026-02', '2026-03', '2026-04', '2026-05', '2026-06', '2026-07', '2026-08', '2026-09', '2026-10', '2026-11', '2026-12']);
    expect(six.map((g) => [!!g.open, g.bars.map((b) => b.series)]).slice(4, 7)).toEqual([[false, [0]], [true, [0]], [false, [1, 2]]]);
    expect(six[6].bars.map((b) => b.value)).toEqual([0.15, 0.2]);
    expect(six[6].facts).toEqual(['vorher 15 % (300 €)', 'nach Optimierungen 20 % (400 €)', 'Verträge für 900 € fällig', 'ohne Änderung in acht von zehn Fällen zwischen 5 % und 25 %']);
    expect(groupsOf(forecast(), saving(), 0, 12).length).toBe(16);
    // Ohne Einsparung gibt es keinen zweiten Balken, sonst sähe Gleiches nach Fortschritt aus.
    expect(groupsOf(forecast(), null, 0, 6).every((g) => g.bars.length === 1)).toBe(true);
  });

  it('kennt die Vereinbarung in Prozent und als Betrag', () => {
    expect([agreedOf(forecast(), saving()), agreedOf(forecast(), saving({ percent: null, eur: 500 })), agreedOf(forecast(), saving({ percent: null })), agreedOf(forecast(), null)]).toEqual([0.2, 0.25, null, null]);
  });
});

describe('Vorher und nach Optimierungen', () => {
  const list = ideas(idea('idea:habit:tobacco', 'Habit', 2400, 'Zigaretten und Tabak'), idea('idea:own:abc', 'OwnHabit', 480, 'Kaffee'));
  async function show(p: BudgetView, i: IdeasView | null = list) {
    const fixture = setup(SavingForecastPanel).create();
    fixture.componentRef.setInput('plan', p);
    fixture.componentRef.setInput('saving', saving());
    fixture.componentRef.setInput('ideas', i);
    await fixture.whenStable();
    const click = async (id: string, inner?: string) => { const x = el(fixture, id)!; (inner ? x.querySelector<HTMLElement>(inner)! : x).click(); await fixture.whenStable(); };
    const type = async (id: string, value: string) => { const f = el(fixture, id) as HTMLInputElement; f.value = value; f.dispatchEvent(new Event('input')); await fixture.whenStable(); };
    return { fixture, click, type };
  }

  it('zeigt die Wirkung des Angehakten; Auswahl, Monat und Zeitraum überstehen neue Daten', async () => {
    const { fixture, click } = await show(plan(forecast()));
    expect([text(fixture, 'rate-before'), text(fixture, 'rate-after')]).toEqual([expect.stringContaining('13 %'), expect.stringContaining('19 %')]);
    expect(text(fixture, 'rate-gain')).toContain('+1.440 €');
    expect(text(fixture, 'forecast-month')).toContain('Juli 2026');
    expect(text(fixture, 'forecast-heavy')).toContain('Im Januar 2027 werden Verträge für 1.500 € fällig');
    await click('lever-idea:own:abc', 'input');
    await click('ahead-12');
    await click('group-2027-01');
    fixture.componentRef.setInput('plan', plan(forecast()));
    fixture.componentRef.setInput('ideas', { ...list });
    await fixture.whenStable();
    expect(text(fixture, 'rate-gain')).toContain('+1.200 €');
    expect(text(fixture, 'forecast-month')).toContain('Januar 2027vorher −15 % (−300 €)');
    expect(el(fixture, 'ahead-12')!.getAttribute('aria-pressed')).toBe('true');
    await click('lever-idea:habit:tobacco', 'input');
    expect([el(fixture, 'rate-after'), el(fixture, 'rate-gain')]).toEqual([null, null]);
  });

  it('sagt nie voraus, was aus dem Geld wird', async () => {
    const { fixture } = await show(plan(forecast()));
    const all = (fixture.nativeElement as HTMLElement).textContent!;
    expect(all).not.toMatch(/Rendite|Stufe|Aktien|Zinseszins|in zehn Jahren/);
    expect(text(fixture, 'forecast-how')).toContain('In 5 von 6 früheren Monaten');
  });

  it('warnt sichtbar, wenn frühere Vorhersagen selten trafen, aber nicht nach zu wenigen Prüfungen', async () => {
    const { fixture } = await show(plan(forecast({ checks: { count: 6, hits: 3 } })));
    expect(text(fixture, 'forecast-doubt')).toContain('Nur 3 von 6');
    fixture.componentRef.setInput('plan', plan(forecast({ checks: { count: 3, hits: 0 } })));
    await fixture.whenStable();
    expect(el(fixture, 'forecast-doubt')).toBeNull();
  });

  it('nennt ohne Vorhersage den Grund und nimmt trotzdem eigene Gewohnheiten an', async () => {
    const { fixture, click, type } = await show(plan(null, { months: 1, readyFrom: '2026-09-01' }));
    expect(text(fixture, 'forecast-early')).toContain('1 von 3 vollen Monaten sind da. Voraussichtlich ab September 2026');
    const [added, removed]: unknown[][] = [[], []];
    fixture.componentInstance.added.subscribe((h) => added.push(h));
    fixture.componentInstance.removed.subscribe((h) => removed.push(h));
    await click('habit-remove');
    await click('habit-add');
    await type('habit-name', 'Zigaretten');
    await type('habit-amount', '12');
    await click('habit-save');
    expect([added, removed]).toEqual([[{ name: 'Zigaretten', perMonth: 52.14 }], ['abc']]);
  });
});
