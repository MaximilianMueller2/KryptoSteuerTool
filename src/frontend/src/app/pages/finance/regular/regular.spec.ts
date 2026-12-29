import { RegularPayment, SpendingView } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { Dismissal, Regular } from './regular';
import { regularOf } from './regular-view';

const TODAY = '2026-12-29';
const regular = (id: string, amount: number, extra: Partial<RegularPayment> = {}): RegularPayment => ({
  id, merchant: id, category: 'Digital', rhythm: 'Monthly', amount, perYear: amount * 12, fixed: true, count: 6, first: '2026-07-05', last: '2026-12-05', next: '2027-01-05', ended: false, step: null, ...extra,
});
const viewOf = (list: RegularPayment[], extra: Partial<SpendingView> = {}): SpendingView => ({ months: [], payments: [], knownUntil: TODAY, bankSince: '2026-01-01', withoutValue: 0, regular: list, doubles: [], dismissed: [], ...extra });

describe('Regelmäßige Zahlungen', () => {
  const raised = regular('Film', -12.99, { step: { from: 9.99, to: 12.99, since: '2026-12-03' } });
  const all = [
    regular('Miete', -800, { category: 'Housing' }), raised, regular('Lohn', 2000, { category: 'Income' }), regular('Depot', -300, { category: 'Moved' }),
    regular('Alt', -20, { ended: true }), regular('Weg', -5), regular('Kfz', -240, { rhythm: 'Yearly', perYear: -240, next: '2027-06-01', category: 'Insurance' }),
  ];
  const double = { id: 'a+b', merchant: 'Laden', amount: -89, first: '2026-12-03', second: '2026-12-04' };

  it('rechnet nur laufende Kosten zusammen und trennt den Rest', () => {
    const v = regularOf(viewOf(all, { dismissed: ['regular:Weg'], doubles: [double] }), TODAY);
    expect(v.costs.map((r) => r.id)).toEqual(['Miete', 'Film', 'Kfz']);
    expect(v.perMonth).toBeCloseTo(800 + 12.99 + 20, 5);
    expect([v.income, v.saved, v.ended, v.hidden].map((l) => l.map((r) => r.id))).toEqual([['Lohn'], ['Depot'], ['Alt'], ['Weg']]);
    expect(v.raised[0].more).toBeCloseTo(36, 5);
    expect(v.soon).toEqual({ count: 2, sum: 812.99, until: '2027-01-12' });
    expect(v.hints).toBe(2);
  });

  it('meldet weder alte noch gesunkene Preise und ohne Funde gar nichts', () => {
    const v = regularOf(viewOf([regular('A', -5, { step: { from: 4, to: 5, since: '2026-03-01' } }), regular('B', -4, { step: { from: 5, to: 4, since: '2026-12-01' } })]), TODAY);
    expect(v.raised).toEqual([]);
    expect(regularOf(viewOf([raised], { dismissed: ['raised:Film:2026-12-03'] }), TODAY).hints).toBe(0);
    expect(regularOf(viewOf([]), TODAY).any).toBe(false);
    expect(regularOf(viewOf([], { doubles: [double], dismissed: ['double:a+b'] }), TODAY).any).toBe(false);
  });

  it('zeigt Hinweise und lässt sie dauerhaft ausblenden', async () => {
    const { create } = setup(Regular);
    const fixture = create();
    fixture.componentRef.setInput('view', regularOf(viewOf(all, { doubles: [double], dismissed: ['regular:Weg'] }), TODAY));
    const sent: Dismissal[] = [];
    fixture.componentInstance.dismissed.subscribe((d) => sent.push(d));
    await fixture.whenStable();
    expect(text(fixture, 'raised')).toContain('Film kostet seit dem 03.12. 12,99 € statt 9,99 €, das sind 36,00 € mehr im Jahr.');
    expect(text(fixture, 'double')).toContain('zweimal 89,00 € am 03.12. und am 04.12.2026');
    (el(fixture, 'double-ok') as HTMLButtonElement).click();
    (el(fixture, 'regular-item-Miete')!.querySelector('[data-testid="hide"]') as HTMLButtonElement).click();
    (el(fixture, 'regular-hidden')!.querySelector('[data-testid="hide"]') as HTMLButtonElement).click();
    expect(sent).toEqual([{ id: 'double:a+b', dismissed: true }, { id: 'regular:Miete', dismissed: true }, { id: 'regular:Weg', dismissed: false }]);
    expect(text(fixture, 'regular-item-Kfz')).not.toContain('im Jahr');
  });
});
