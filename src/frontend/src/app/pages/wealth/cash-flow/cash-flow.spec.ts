import { CashFlowMonth, CashFlowView } from '../../../core/api/wealth-api';
import { el, setup, text } from '../../../testing';
import { CashFlow } from './cash-flow';
import { FLOW_TOPICS, periodsOf, topicsOf, windowOf } from './flow-topics';

const month = (key: string, over: Partial<CashFlowMonth> = {}): CashFlowMonth => ({ month: `${key}-01`, income: 0, spending: 0, dividends: 0, interest: 0, rewards: 0, fees: 0, taxes: 0, paidIn: 0, paidOut: 0, ...over });
/** 14 Monate bis Dezember 2026. */
const long = (over: Partial<CashFlowMonth>): CashFlowMonth[] => Array.from({ length: 14 }, (_, i) => month(i < 2 ? `2025-${11 + i}` : `2026-${String(i - 1).padStart(2, '0')}`, over));
const view = (months: CashFlowMonth[], over: Partial<CashFlowView> = {}): CashFlowView => ({ months, bankSince: null, hasCards: false, withoutValue: 0, ...over });

async function open(flow: CashFlowView) {
  const fixture = setup(CashFlow).create();
  fixture.componentRef.setInput('flow', flow);
  await fixture.whenStable();
  const click = async (id: string) => {
    const target = el(fixture, id)!;
    (target.querySelector('button') ?? (target as HTMLButtonElement)).click();
    await fixture.whenStable();
  };
  return { fixture, click, bars: () => fixture.nativeElement.querySelectorAll('ks-period-bars button').length };
}

describe('Geldfluss', () => {
  it('fasst Monate zu Jahren zusammen, Abgänge negativ', () => {
    const months = [month('2025-12', { income: 5, spending: 3 }), month('2026-01', { income: 10, spending: 4 }), month('2026-02', { spending: 1 })];
    expect(periodsOf(months, FLOW_TOPICS[0], 'year')).toEqual([{ key: '2025', values: [5, -3] }, { key: '2026', values: [10, -5] }]);
    expect(periodsOf(months, FLOW_TOPICS[0], 'month')[2]).toEqual({ key: '2026-02', values: [0, -1] });
  });

  it('nennt nur Themen und Reihen, zu denen es etwas gibt', () => {
    expect(topicsOf([month('2026-01', { interest: 2, taxes: -1 })]).map((t) => [t.id, t.series.map((s) => s.key)])).toEqual([['earnings', ['interest']], ['costs', ['taxes']]]);
    expect(topicsOf([month('2026-01')])).toEqual([]);
  });

  it('blättert in vollen Fenstern und bleibt am Rand gefüllt', () => {
    const all = Array.from({ length: 30 }, (_, i) => ({ key: `${i}`, values: [] }));
    const keys = (end: string | null) => { const w = windowOf(all, end); return [w.shown[0].key, w.shown.at(-1)!.key, w.older, w.newer]; };
    expect(keys(null)).toEqual(['18', '29', '17', null]);
    expect(keys('17')).toEqual(['6', '17', '11', '29']);
    expect(keys('11')).toEqual(['0', '11', null, '23']);
    expect(keys('weg')).toEqual(['18', '29', '17', null]);
    expect(windowOf(all.slice(0, 3), null)).toEqual({ shown: all.slice(0, 3), older: null, newer: null });
  });

  it('zeigt Einnahmen, Ausgaben und was übrig bleibt', async () => {
    const { fixture, click } = await open(view([month('2026-11', { income: 2000, spending: 1500 }), month('2026-12', { income: 2100, spending: 2300 })], { bankSince: '2026-11-01' }));
    expect(text(fixture, 'flow-title')).toBe('November 2026 – Dezember 2026');
    expect(text(fixture, 'flow-figures')).toMatch(/Einnahmen ?4\.100 €.*Ausgaben ?3\.800 €.*Übrig ?\+300 €.*150 € im Monat/);
    expect(el(fixture, 'flow-gap')).toBeNull();
    await click('bar-2026-12');
    expect(text(fixture, 'flow-title')).toBe('Dezember 2026');
    expect(text(fixture, 'flow-figures')).toMatch(/Übrig ?−200 €/);
    expect(text(fixture, 'flow-table')).toMatch(/Dezember 2026 ?2\.100 € ?2\.300 €.*November 2026/);
    await click('flow-all');
    expect(text(fixture, 'flow-title')).toContain('November');
  });

  it('sagt, was ohne Bankkonto oder vor dem ersten Umsatz fehlt', async () => {
    const cards = await open(view([month('2026-12', { spending: 20 })], { hasCards: true, withoutValue: 2 }));
    expect(text(cards.fixture, 'flow-gap')).toContain('nur Kartenzahlungen');
    expect(el(cards.fixture, 'flow-gap')!.querySelector('a')!.getAttribute('href')).toBe('/konten');
    expect(text(cards.fixture, 'flow-figures')).not.toContain('Übrig');
    expect(text(cards.fixture, 'flow-without')).toContain('2 Buchungen');
    cards.fixture.componentRef.setInput('flow', view([month('2026-10', { spending: 9 }), month('2026-12', { income: 1, spending: 20 })], { hasCards: true, bankSince: '2026-12-02' }));
    await cards.fixture.whenStable();
    expect(text(cards.fixture, 'flow-gap')).toContain('ab dem 02.12.2026');
    // Über Monate ohne Bank gerechnet wäre „übrig“ falsch.
    expect(text(cards.fixture, 'flow-figures')).not.toContain('Übrig');
    await cards.click('bar-2026-12');
    expect(text(cards.fixture, 'flow-figures')).toMatch(/Übrig ?−19,00 €/);
  });

  it('behält Thema, Zeitraum und Säule, wenn neue Daten kommen', async () => {
    const { fixture, click, bars } = await open(view(long({ interest: 1, paidIn: 10 })));
    await click('flow-deposits');
    await click('flow-older');
    await click('bar-2025-12');
    expect(text(fixture, 'flow-title')).toBe('Dezember 2025');
    fixture.componentRef.setInput('flow', view(long({ interest: 2, paidIn: 11 })));
    await fixture.whenStable();
    expect([text(fixture, 'flow-title'), text(fixture, 'flow-figures')]).toEqual(['Dezember 2025', expect.stringContaining('11,00 €')]);
    await click('flow-year');
    expect([bars(), text(fixture, 'flow-title')]).toEqual([2, '2025 – 2026']);
    fixture.componentRef.setInput('flow', view(long({ interest: 2, paidIn: 12 })));
    await fixture.whenStable();
    expect([bars(), text(fixture, 'flow-figures')]).toEqual([2, expect.stringContaining('168 €')]);
  });

  it('zeigt ohne Werte gar nichts', async () => {
    const { fixture } = await open(view([month('2026-12')]));
    expect(el(fixture, 'cash-flow')).toBeNull();
  });
});
