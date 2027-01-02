import { WealthClass, WealthHistoryView, WealthPosition, WealthView } from '../../../core/api/wealth-api';
import { el, setup, text } from '../../../testing';
import { durationOf, reachOf, usableOf, yearAgo } from './reach-view';
import { WealthReach } from './wealth-reach';

const position = (c: WealthClass, eur: number | null): WealthPosition => ({ class: c, name: c, symbol: null, accountId: null, account: null, quantity: null, priceEur: null, valueEur: eur, valuedOn: null, costEur: null, basis: 'Manual', uncertain: false, assetId: null, possessionId: null, coin: null, coinPerUnit: null });
const wealth = (values: Partial<Record<WealthClass, number | null>>): WealthView => ({
  atUtc: '2027-01-15T10:00:00Z', totalEur: 0, cashHints: [], problems: [],
  groups: (Object.entries(values) as [WealthClass, number | null][]).map(([c, eur]) => ({ class: c, valueEur: eur ?? 0, withoutValue: [], positions: [position(c, eur)] })),
});
const DAY = '2027-01-15';

describe('Wie lange reicht dein Geld?', () => {
  it('rechnet erst das Konto, dann was verkauft werden muss, und nennt je Bereich, bis wann es reicht', () => {
    const r = reachOf(wealth({ Crypto: 8_000, Securities: 20_000, Cash: 4_000 }), 2_000, DAY)!;
    expect(r.months).toBe(16);
    expect(r.parts.map((p) => [p.id, p.until])).toEqual([['Cash', 'bis März 2027'], ['Securities', 'bis Januar 2028'], ['Crypto', 'bis Mai 2028']]);
    expect(r.parts.reduce((s, p) => s + p.width, 0)).toBeCloseTo((16 / 24) * 100, 9);
    expect(r.ticks.map((t) => t.label)).toEqual(['6', '12', '18', '24 Monate']);
  });

  it('lässt weg, was sich nicht schnell ausgeben lässt, und zieht Schulden nicht stillschweigend ab', () => {
    const r = reachOf(wealth({ Cash: 6_000, RealEstate: 250_000, Other: 9_000, Debt: -40_000 }), 2_000, DAY)!;
    expect([r.months, r.tied.map((t) => t.label), r.debts]).toEqual([3, ['Immobilien', 'Sonstiges'], 40_000]);
  });

  it('sagt nichts ohne Ausgaben, ohne Verfügbares und zählt Unbekanntes nicht als Wert', () => {
    expect([reachOf(wealth({ Cash: 5_000 }), null, DAY), reachOf(wealth({ Cash: 5_000 }), 0, DAY), reachOf(wealth({ RealEstate: 5_000 }), 1_000, DAY)]).toEqual([null, null, null]);
    expect(usableOf(wealth({ Cash: 5_000, Crypto: null }))).toBe(5_000);
  });

  it('gleicht ein überzogenes Konto zuerst aus', () => {
    const r = reachOf(wealth({ Cash: -1_000, Securities: 5_000 }), 1_000, DAY)!;
    expect([r.months, r.parts.map((p) => p.id), r.parts[0].until]).toEqual([4, ['Securities'], 'bis Mai 2027']);
  });

  it('rundet die Dauer immer ab', () => {
    expect([0.9, 1.9, 11.99, 12, 13, 40.7, 130, 900].map(durationOf)).toEqual(['Weniger als einen Monat', '1 Monat', '11 Monate', '1 Jahr', '1 Jahr und 1 Monat', '3 Jahre und 4 Monate', '10 Jahre', 'Länger als 50 Jahre']);
  });

  it('bleibt bei sehr viel Geld auf der Leiste', () => {
    const r = reachOf(wealth({ Cash: 1_000, Securities: 9_000_000 }), 1_000, DAY)!;
    expect(r.parts.at(-1)!.until).toBe('länger als 50 Jahre');
    expect(r.parts.reduce((s, p) => s + p.width, 0)).toBeCloseTo(100, 9);
  });

  it('vergleicht mit dem Vorjahr nur, wenn damals schon alles erfasst war', () => {
    const past = (days: number): WealthHistoryView => ({ start: '2026-01-01', withoutPrice: [], incomplete: false, classes: [{ class: 'Cash', values: Array.from({ length: days }, (_, i) => (i === days - 366 ? 3_000 : 5_000)), gain: null }] });
    const v = wealth({ Cash: 5_000 });
    expect(yearAgo(past(400), v, 1_000)).toBe(3);
    expect(yearAgo(past(300), v, 1_000)).toBeNull();
    expect(yearAgo(past(400), wealth({ Cash: 5_000, Crypto: 100 }), 1_000)).toBeNull();
    expect(yearAgo({ ...past(400), refreshing: true }, v, 1_000)).toBeNull();
  });
});

describe('Wie lange reicht dein Geld? Karte', () => {
  const open = async (v: WealthView, plan: unknown) => {
    const { http, create } = setup(WealthReach);
    const fixture = create();
    fixture.componentRef.setInput('view', v);
    await fixture.whenStable();
    http.expectOne('/api/finance/plan').flush(plan as object);
    await fixture.whenStable();
    return fixture;
  };

  it('nimmt die gemessenen Ausgaben aus dem Finanzplan und gibt keinen Rat', async () => {
    const f = await open(wealth({ Cash: 6_000, Debt: -500 }), { costs: 2_000, refreshing: false });
    expect(text(f, 'reach-duration')).toBe('3 Monate');
    expect(text(f, 'reach-without')).toContain('Die Raten stecken schon in deinen Ausgaben.');
    expect(el(f, 'reach-costs')).toBeNull();
    expect(text(f, 'reach')).not.toMatch(/solltest|lohnt|empf/i);
  });

  it('fragt ohne Bankkonto nach den Ausgaben und rechnet sofort', async () => {
    const f = await open(wealth({ Cash: 6_000 }), null);
    expect(el(f, 'reach-duration')).toBeNull();
    const field = el(f, 'reach-costs') as HTMLInputElement;
    field.value = '1.500';
    field.dispatchEvent(new Event('input'));
    await f.whenStable();
    expect(text(f, 'reach-duration')).toBe('4 Monate');
  });

  it('fehlt, wenn nichts Verfügbares bekannt ist', async () => {
    expect(el(await open(wealth({ RealEstate: 100_000 }), null), 'reach')).toBeNull();
  });
});
