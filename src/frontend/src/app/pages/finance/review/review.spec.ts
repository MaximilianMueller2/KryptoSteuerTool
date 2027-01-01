import { Payment, PaymentCategory, RegularPayment, SpendingMonth, SpendingView } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { Review } from './review';
import { figuresOf, headlineOf, reviewOf, reviewable, yearOf } from './review-view';

let ids = 0;
const pay = (day: string, amount: number, category: PaymentCategory, merchant = 'Laden'): Payment => ({ id: `p${ids++}`, accountId: 'a', day, amount, merchant, purpose: null, category, basis: 'Name', alike: 1 });
const MONTHS = ['2026-01', '2026-02', '2026-03', '2026-04', '2026-05', '2026-06'];
const regular = (id: string, over: Partial<RegularPayment> = {}): RegularPayment => ({ id, merchant: id, category: 'Digital', rhythm: 'Monthly', amount: -10, perYear: -120, fixed: true, count: 5, first: '2026-01-03', last: '2026-05-03', next: '2026-06-03', ended: false, step: null, ...over });
function viewOf(extra: Payment[] = [], over: Partial<SpendingView> = {}): SpendingView {
  const payments = [...MONTHS.flatMap((m) => [pay(`${m}-01`, 2000, 'Income', 'Arbeit'), pay(`${m}-02`, -800, 'Housing', 'Miete'), pay(`${m}-05`, -200, 'Groceries', 'Markt'), pay(`${m}-20`, -300, 'Moved', 'Depot')]), ...extra];
  return {
    months: MONTHS.map((month): SpendingMonth => {
      const [spent, list]: [SpendingMonth['spent'], Payment[]] = [{}, payments.filter((p) => p.day.startsWith(month))];
      for (const p of list) if (!['Income', 'Moved'].includes(p.category)) spent[p.category] = (spent[p.category] ?? 0) - p.amount;
      return { month: `${month}-01`, spent, income: list.filter((p) => p.category === 'Income').reduce((s, p) => s + p.amount, 0) };
    }),
    payments, knownUntil: '2026-06-10', bankSince: '2026-01-01', withoutValue: 0, regular: [], doubles: [], dismissed: [], ...over,
  };
}

describe('Rückblick auf einen Monat', () => {
  it('zeigt nur volle Monate mit Bank', () => {
    expect(reviewable(viewOf())).toEqual(['2026-02-01', '2026-03-01', '2026-04-01', '2026-05-01']);
    expect(reviewable(viewOf([], { bankSince: '2026-04-10' }))).toEqual(['2026-05-01']);
    expect(reviewable(viewOf([], { bankSince: null }))).toEqual([]);
  });

  it('nennt Übriges, Abweichungen samt größter Zahlung und keine Umbuchungen', () => {
    const r = reviewOf(viewOf([pay('2026-05-10', -480, 'Travel', 'Reisebüro'), pay('2026-05-11', -20, 'Travel', 'Bus'), pay('2026-05-12', 150, 'Groceries', 'Markt'), pay('2026-05-13', -10, 'Leisure')]), '2026-05-01');
    expect([r.income, r.spent, r.left, r.usualLeft]).toEqual([2000, 1360, 640, 1000]);
    expect(r.changes.map((c) => [c.id, c.change, c.main?.merchant])).toEqual([['Travel', 500, 'Reisebüro'], ['Groceries', -150, undefined]]);
    // Jede Abweichung bringt ihre Zahlungen mit, damit niemand suchen muss.
    expect(r.changes[0].payments.map((p) => p.merchant)).toContain('Reisebüro');
    expect(r.largest.map((p) => p.merchant)).toEqual(['Miete', 'Reisebüro', 'Markt', 'Bus', 'Laden']);
  });

  it('vergleicht erst ab drei vollen Monaten davor', () => {
    const r = reviewOf(viewOf([pay('2026-04-10', -480, 'Travel')]), '2026-04-01');
    expect([r.usualLeft, r.changes]).toEqual([null, []]);
  });

  it('meldet neue, beendete und teurere Verträge, aber keine, die nur neu zu sehen sind', () => {
    const list = [
      regular('Neu', { first: '2026-05-04' }), regular('Versicherung', { first: '2026-05-04', rhythm: 'Yearly' }), regular('Vorbei', { ended: true, next: '2026-05-20' }),
      regular('Film', { amount: -12, step: { from: 9, to: 12, since: '2026-05-03' } }), regular('Miete', { amount: -800 }), regular('Weg', { first: '2026-05-04' }), regular('Lohn', { first: '2026-05-04', amount: 5, category: 'Income' }),
    ];
    const r = reviewOf(viewOf([], { regular: list, dismissed: ['regular:Weg'] }), '2026-05-01');
    expect(r.contracts.map((n) => `${n.name}: ${n.what}, ${n.value}`)).toEqual(['Neu: neu, monatlich, 10,00 €', 'Vorbei: nicht mehr abgebucht, bisher monatlich, 10,00 €', 'Film: teurer, bisher 9,00 €, 12,00 €']);
    expect(r.largest.map((p) => p.merchant)).toEqual(['Markt']);
  });

  it('sagt in einem Satz, wie der Monat war und was den Ausschlag gab', () => {
    const say = (extra: Payment[], month = '2026-05-01') => { const h = headlineOf(reviewOf(viewOf(extra), month)); return [h.main, h.why]; };
    expect(say([])).toEqual(['1.000 € sind übrig geblieben, so viel wie üblich.', null]);
    expect(say([pay('2026-05-10', -480, 'Travel', 'Reisebüro')])).toEqual(['520 € sind übrig geblieben, 480 € weniger als üblich.', expect.stringMatching(/^Den Ausschlag gab .*: 480 € mehr als sonst\.$/)]);
    expect(say([pay('2026-05-10', 400, 'Income', 'Arbeit')])).toEqual(['1.400 € sind übrig geblieben, 400 € mehr als üblich.', 'Es kamen 400 € mehr herein als sonst.']);
    expect(say([pay('2026-05-10', -1500, 'Shopping', 'Möbel')])[0]).toBe('Es ging 500 € mehr hinaus, als hereinkam.');
    // Viele kleine Abweichungen: Dann gibt nicht eine den Ausschlag, und das wird auch nicht behauptet.
    expect(say([pay('2026-05-10', -50, 'Travel'), pay('2026-05-11', -50, 'Leisure'), pay('2026-05-12', -50, 'Shopping')])[1]).toBeNull();
    expect(say([], '2026-04-01')).toEqual(['1.000 € sind übrig geblieben.', null]);
  });

  it('stellt jede Zahl neben das Übliche und färbt Mehrausgaben nie grün', () => {
    const r = reviewOf(viewOf([pay('2026-05-10', -480, 'Travel')]), '2026-05-01');
    expect(figuresOf(r).map((f) => [f.label, f.value, f.compare, f.tone])).toEqual([['Eingenommen', '2.000 €', 'wie üblich', ''], ['Ausgegeben', '1.480 €', '+480 € zu üblich', 'down'], ['Übrig', '520 €', '−480 € zu üblich', 'down']]);
    expect(figuresOf(reviewOf(viewOf(), '2026-04-01')).map((f) => f.compare)).toEqual(['', '', '']);
  });

  it('zeigt höchstens zwölf Monate, den gewählten immer dabei', () => {
    const months = Array.from({ length: 15 }, (_, i) => `m${i}`);
    expect([yearOf(months, 'm14').length, yearOf(months, 'm14')[0], yearOf(months, 'm1')[0], yearOf(['a', 'b'], 'a')]).toEqual([12, 'm3', 'm1', ['a', 'b']]);
  });

  it('zeigt neben den Unterschieden gleich viele größte Ausgaben und ohne Unterschiede alles untereinander', async () => {
    const fixture = setup(Review).create();
    const show = async (extra: Payment[]) => { fixture.componentRef.setInput('view', viewOf(extra)); await fixture.whenStable(); };
    const rows = (id: string) => el(fixture, id)?.querySelectorAll(':scope > li').length ?? 0;
    const stacked = () => el(fixture, 'review-different')!.closest('.pair')!.classList.contains('stacked');
    await show([]);
    expect([stacked(), rows('review-changes'), rows('review-largest')]).toEqual([true, 0, 2]);
    const more = (['Shopping', 'Travel', 'EatingOut'] as const).map((c, i) => pay(`2026-05-1${i}`, -700 - i, c, `Laden ${i}`));
    await show(more);
    expect([stacked(), rows('review-changes'), rows('review-largest')]).toEqual([false, 3, 3]);
  });

  it('beginnt mit dem letzten vollen Monat; der gewählte bleibt bei neuen Daten stehen', async () => {
    const { create } = setup(Review);
    const fixture = create();
    fixture.componentRef.setInput('view', viewOf());
    await fixture.whenStable();
    expect(text(fixture, 'review-month')).toBe('Mai 2026');
    expect(text(fixture, 'figure-left')).toContain('1.000 €');
    expect(text(fixture, 'review-same')).toContain('Nichts Auffälliges');
    expect((el(fixture, 'review-newer') as HTMLButtonElement).disabled).toBe(true);
    (el(fixture, 'bar-2026-04-01') as HTMLElement).click();
    fixture.componentRef.setInput('view', viewOf([pay('2026-04-09', -1500, 'Shopping', 'Möbel')]));
    await fixture.whenStable();
    expect(text(fixture, 'review-month')).toBe('April 2026');
    expect(text(fixture, 'figure-left')).toContain('Fehlbetrag');
    expect(el(fixture, 'bar-2026-04-01')!.getAttribute('aria-label')).toBe('April 2026: 500 € zu wenig');
    expect(text(fixture, 'review-same')).toContain('drei volle Monate');
    expect(el(fixture, 'review-all')!.getAttribute('href')).toBe('/finanzplan?ansicht=ausgaben&eintrag=2026-04');
  });
});
