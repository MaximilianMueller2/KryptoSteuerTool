import { WealthPage } from './wealth-page/wealth-page';
import { WealthDay, WealthPosition, WealthView } from '../../core/api/wealth-api';
import { el, setup, text } from '../../testing';
import { parseAmount } from './amount';
import { changes, coinsOf, daily, mergeCoins, withLive } from './wealth-classes';

const position = (over: Partial<WealthPosition>): WealthPosition => ({
  class: 'Crypto', name: 'Bitcoin', symbol: 'BTC', accountId: 'a1', account: 'Börse', quantity: 0.5, priceEur: 50000, valueEur: 25000, valuedOn: null, costEur: 20000,
  basis: 'Exchange', uncertain: false, assetId: 'x1', possessionId: null, coin: null, coinPerUnit: null, ...over,
});
const day = (d: string, totalEur: number, crypto = totalEur): WealthDay => ({ day: d, totalEur, byClass: { Crypto: crypto } });
const view = (over: Partial<WealthView> = {}): WealthView => ({
  atUtc: '2026-12-26T10:00:00Z', totalEur: 24000, cashHints: [], problems: [], history: [day('2026-12-26', 24000)],
  groups: [
    { class: 'Crypto', valueEur: 25000, positions: [position({}), position({ name: 'ZZZ', symbol: 'ZZZ', priceEur: null, valueEur: null, costEur: null })], withoutValue: ['ZZZ'] },
    { class: 'Debt', valueEur: -1000, withoutValue: [], positions: [position({ class: 'Debt', name: 'Kredit', symbol: null, quantity: null, priceEur: null, valueEur: 1000, valuedOn: '2026-12-01', costEur: null, basis: 'Manual', assetId: null, possessionId: 'p1' })] },
  ],
  ...over,
});

async function open(v: WealthView) {
  const { http, create } = setup(WealthPage);
  const fixture = create();
  http.expectOne('/api/wealth').flush(v);
  await fixture.whenStable();
  const type = (id: string, value: string) => {
    const input = el(fixture, id) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  return { http, fixture, type, click };
}

describe('Cockpit', () => {
  it('zeigt Summe, Anteile, Gewinn und nennt Positionen ohne Kurs', async () => {
    const { fixture } = await open(view());
    expect(text(fixture, 'total')).toBe('24.000 €');
    expect(text(fixture, 'shares')).toContain('100 %');
    expect(text(fixture, 'without-value')).toContain('ZZZ');
    expect(text(fixture, 'group-Crypto')).toContain('+5.000 € (+25,0 %)');
    expect(text(fixture, 'group-Crypto')).toContain('kein Kurs');
    expect(text(fixture, 'group-Debt')).toContain('Wert vom 01.12.2026');
    expect(el(fixture, 'history-start')).not.toBeNull();
  });

  it('führt ohne Daten zu den Konten', async () => {
    const { fixture } = await open(view({ groups: [], history: [], totalEur: 0 }));
    expect(el(fixture, 'empty')?.querySelector('a')?.getAttribute('href')).toBe('/konten');
  });

  it('trägt einen Besitz ein und lädt neu', async () => {
    const { http, fixture, type, click } = await open(view());
    await click('add');
    expect((el(fixture, 'possession-save') as HTMLButtonElement).disabled).toBe(true);
    await click('class-Metals');
    type('possession-name', 'Gold');
    type('possession-amount', '3.500,50');
    await fixture.whenStable();
    await click('possession-save');
    const request = http.expectOne({ method: 'POST', url: '/api/wealth/possessions' });
    expect(request.request.body).toEqual({ name: 'Gold', class: 'Metals', valueEur: 3500.5, valuedOn: null, accountId: null });
    request.flush({});
    http.expectOne('/api/wealth').flush(view());
    await fixture.whenStable();
    expect(el(fixture, 'possession-form')).toBeNull();
  });

  it('ändert und entfernt eigene Einträge', async () => {
    const { http, fixture, click } = await open(view());
    await click('edit');
    expect((el(fixture, 'possession-amount') as HTMLInputElement).value).toBe('1.000');
    await click('possession-save');
    http.expectOne({ method: 'PUT', url: '/api/wealth/possessions/p1' }).flush({});
    http.expectOne('/api/wealth').flush(view());
    await fixture.whenStable();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    await click('remove');
    http.expectOne({ method: 'DELETE', url: '/api/wealth/possessions/p1' }).flush(null);
    confirm.mockRestore();
  });

  it('nimmt den heutigen Kurs eines Wertpapiers und das Guthaben beim Broker entgegen', async () => {
    const etf = position({ class: 'Securities', name: 'Welt-ETF', symbol: 'IE0', quantity: 10, priceEur: 100, valueEur: 1000, valuedOn: '2025-03-03', costEur: null, basis: 'Bookings', assetId: 'e1', uncertain: true });
    const { http, fixture, type, click } = await open(view({ cashHints: [{ accountId: 'a2', account: 'Broker' }], groups: [{ class: 'Securities', valueEur: 1000, positions: [etf], withoutValue: [] }] }));
    expect(text(fixture, 'position')).toContain('Kurs vom 03.03.2025');
    expect(el(fixture, 'uncertain')).not.toBeNull();
    await click('quote');
    type('quote-price', '120,5');
    await fixture.whenStable();
    await click('quote-save');
    expect(http.expectOne({ method: 'PUT', url: '/api/wealth/quotes/e1' }).request.body).toEqual({ eurPrice: 120.5 });
    (el(fixture, 'cash-hint')!.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect((el(fixture, 'possession-name') as HTMLInputElement).value).toBe('Guthaben bei Broker');
  });
});

describe('Rechenhelfer des Cockpits', () => {
  it('vergleicht nur mit Ständen, die zur Beschriftung passen', () => {
    const history = [day('2026-11-26', 100), day('2026-12-25', 200), day('2026-12-26', 150)];
    expect(changes(history)).toEqual([{ label: 'seit gestern', eur: -50, percent: -25 }, { label: 'in 30 Tagen', eur: 50, percent: 50 }]);
    expect(changes([day('2026-12-24', 1), day('2026-12-26', 2)])).toEqual([]);
    expect(changes([])).toEqual([]);
  });

  it('fasst denselben Coin zusammen, ohne einen Kaufpreis zu erfinden', () => {
    const merged = mergeCoins([position({}), position({ account: 'Zweite', quantity: 1, valueEur: 50000, costEur: null }), position({ class: 'Securities', symbol: 'A' }), position({ class: 'Securities', symbol: 'A' })]);
    expect(merged.map((p) => [p.symbol, p.quantity, p.valueEur, p.costEur, p.account])).toEqual([
      ['BTC', 1.5, 75000, null, 'Börse, Zweite'], ['A', 0.5, 25000, 20000, 'Börse'], ['A', 0.5, 25000, 20000, 'Börse'],
    ]);
  });

  it('füllt Lücken mit dem letzten Stand', () => {
    expect(daily([day('2026-12-01', 10, 4), day('2026-12-04', 20, 5)], 'all')).toEqual({ start: '2026-12-01', values: [10, 10, 10, 20] });
    expect(daily([day('2026-12-01', 10, 4), day('2026-12-02', 20, 5)], 'Cash').values).toEqual([0, 0]);
  });

  it('liest deutsche Beträge', () => {
    expect(['1.234,56', '12.500', '1234.5', '99,90 €', '1.000.000'].map(parseAmount)).toEqual([1234.56, 12500, 1234.5, 99.9, 1000000]);
    expect(['', 'abc', '-5', '1,2,3'].map(parseAmount)).toEqual([null, null, null, null]);
  });
});

describe('laufende Kurse im Cockpit', () => {
  const live = { atUtc: '2026-12-26T10:00:05Z', eurPrices: { BTC: 60000, XRP: 2 } };
  const v = view({
    groups: [
      { class: 'Crypto', valueEur: 25000, withoutValue: ['ZZZ'], positions: [position({ coin: 'BTC', coinPerUnit: 1 }), position({ name: 'ZZZ', symbol: 'ZZZ', coin: 'ZZZ', coinPerUnit: 1, priceEur: null, valueEur: null })] },
      { class: 'Securities', valueEur: 1500, withoutValue: [], positions: [
        position({ class: 'Securities', name: 'XRP-Fonds', quantity: 10, priceEur: 50, valueEur: 500, coin: 'XRP', coinPerUnit: 37 }), position({ class: 'Securities', name: 'Aktie', quantity: 1, priceEur: 1000, valueEur: 1000 })] },
      { class: 'Debt', valueEur: -1000, withoutValue: [], positions: [position({ class: 'Debt', quantity: null, priceEur: null, valueEur: 1000 })] },
    ],
  });

  it('rechnet Werte, Gruppen und Summe nach und lässt Aktien und Coins ohne Kurs stehen', () => {
    const now = withLive(v, live);
    expect(coinsOf(v)).toEqual(['BTC', 'ZZZ', 'XRP']);
    expect(now.groups.map((g) => g.valueEur)).toEqual([30000, 1740, -1000]);
    expect(now.totalEur).toBe(30740);
    expect(now.groups[0].withoutValue).toEqual(['ZZZ']);
    expect(now.atUtc).toBe(live.atUtc);
    expect(withLive(v, { atUtc: null, eurPrices: {} })).toBe(v);
  });
});
