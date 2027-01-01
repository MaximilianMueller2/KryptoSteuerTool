import { AccountLedgerStatus, Connection } from '../../../core/api/models';
import { WealthPlace, WealthPosition, WealthView } from '../../../core/api/wealth-api';
import { el, setup, text } from '../../../testing';
import { momentText, placesOf } from './places';
import { WealthPlaces } from './wealth-places';

const NOW = '2026-12-29T12:00:00Z';
const position = (over: Partial<WealthPosition>): WealthPosition => ({
  class: 'Crypto', name: 'Bitcoin', symbol: 'BTC', accountId: 'a', account: 'Börse', quantity: 1, priceEur: 600, valueEur: 600, valuedOn: null, costEur: null,
  basis: 'Exchange', uncertain: false, assetId: 'x', possessionId: null, coin: 'BTC', coinPerUnit: 1, ...over,
});
const place = (over: Partial<WealthPlace>): WealthPlace => ({ accountId: 'a', account: 'Börse', platform: 'Bitget', type: 'Exchange', source: 'Live', atUtc: NOW, lastBookingUtc: '2026-12-01T10:00:00Z', ...over });
const ledger = (over: Partial<AccountLedgerStatus>): AccountLedgerStatus => ({ accountId: 'b', account: 'Depot', platform: 'TradeRepublic', transactionCount: 5, lastUpdatedUtc: '2026-12-26T12:00:00Z', ...over }) as AccountLedgerStatus;
const connection = (over: Partial<Connection>): Connection => ({ accountId: 'a', account: 'Börse', provider: 'bitget', bookings: true, live: true, providerName: 'Bitget', running: false, lastSyncAtUtc: NOW, error: null, newTransactions: 0, ...over });
const view = (positions: WealthPosition[], places: WealthPlace[]): WealthView => ({
  atUtc: NOW, totalEur: 0, cashHints: [], problems: [], places,
  groups: [{ class: 'Crypto', valueEur: 0, withoutValue: [], positions: positions.filter((p) => p.class !== 'Debt') }, ...(positions.some((p) => p.class === 'Debt') ? [{ class: 'Debt' as const, valueEur: 0, withoutValue: [], positions: positions.filter((p) => p.class === 'Debt') }] : [])],
});
const of = (v: WealthView, l: AccountLedgerStatus[] = [], c: Connection[] = [], stale: Parameters<typeof placesOf>[2] = []) => placesOf(v, l, stale, c, Date.parse(NOW));

describe('Wo liegt mein Geld?', () => {
  it('fasst je Konto und eigenem Eintrag zusammen, der größte Ort zuerst', () => {
    const v = view(
      [position({}), position({ valueEur: null, name: 'ZZZ', symbol: 'ZZZ' }), position({ accountId: 'b', valueEur: 300 }), position({ accountId: null, possessionId: 'p', name: 'Tagesgeld', class: 'Cash', valueEur: 100, valuedOn: '2026-12-02' }), position({ accountId: null, possessionId: 'd', name: 'Kredit', class: 'Debt', valueEur: 5000 })],
      [place({ accountId: 'b', account: 'Depot', platform: 'TradeRepublic', type: 'Broker', source: 'Bookings', atUtc: null }), place({})],
    );
    const { places, live, debt } = of(v, [ledger({})]);
    expect(places.map((p) => [p.name, p.valueEur, Math.round(p.share), p.unpriced])).toEqual([['Börse', 600, 60, 1], ['Depot', 300, 30, 0], ['Tagesgeld', 100, 10, 0]]);
    expect(places.map((p) => p.stand)).toEqual(['live', 'laut Export vor 3 Tagen', 'eingetragen am 02.12.2026']);
    expect(Math.round(live)).toBe(60);
    expect(debt).toBe(true);
  });

  it('nennt bei einer Störung den letzten Stand und nie „live“', () => {
    const stored = place({ source: 'Stored', atUtc: '2026-12-29T08:12:00Z' });
    expect(of(view([position({})], [stored]), [], [connection({ error: 'weg' })]).places[0]).toMatchObject({ tone: 'warn', stand: 'gerade nicht erreichbar, Stand heute 09:12', step: 'check' });
    expect(of(view([position({})], [stored]), [], [connection({})]).places[0]).toMatchObject({ tone: 'plain', stand: 'Stand heute 09:12', step: null });
    expect(momentText('2026-12-27T08:12:00Z', Date.parse(NOW))).toBe('27.12.2026');
  });

  it('nennt den nächsten Schritt nur, wo einer hilft', () => {
    const step = (p: Partial<WealthPlace>, stale: Parameters<typeof placesOf>[2] = [], c: Connection[] = []) => of(view([position({})], [place({ source: 'Bookings', atUtc: null, ...p })]), [], c, stale).places[0].step;
    const old = [{ id: 'a', name: 'Börse', platform: '', reason: 'old' as const, text: '' }];
    expect(step({})).toBe('connect');
    expect(step({ platform: 'ScalableCapital', type: 'Broker' })).toBe('connect');
    expect(step({ platform: 'ING', type: 'Broker' })).toBeNull();
    expect(step({ platform: 'ScalableCapital', type: 'Broker' }, old)).toBe('upload');
    expect(step({ source: 'CashLive', atUtc: NOW, platform: 'TradeRepublic', type: 'Broker' }, old, [connection({ provider: 'bank', bookings: false, live: false })])).toBe('upload');
    expect(step({ lastBookingUtc: null })).toBe('connect');
    expect(step({ platform: 'ING', type: 'Broker', lastBookingUtc: null })).toBe('upload');
    expect(step({ platform: 'Ledger', type: 'Wallet' })).toBe('connect');
    expect(step({ platform: 'Ledger', type: 'Wallet' }, [], [connection({ provider: 'wallet', bookings: false, live: false })])).toBeNull();
    const cardano = of(view([position({ name: 'Cardano', symbol: 'ADA' })], [place({ source: 'Bookings', atUtc: null, platform: 'Ledger', type: 'Wallet' })]));
    expect(cardano.places[0].step).toBeNull();
  });

  it('führt ein Bankkonto ohne Verbindung zum Verbinden, nicht zum Export', () => {
    const giro = place({ platform: 'ING', type: 'Bank', source: 'Bookings', atUtc: null, lastBookingUtc: null });
    expect(of(view([], [giro])).empty[0]).toMatchObject({ stand: 'noch nicht verbunden', step: 'connect' });
    expect(of(view([position({})], [{ ...giro, source: 'Stored', atUtc: '2026-12-29T08:12:00Z' }])).places[0]).toMatchObject({ stand: 'Stand heute 09:12', step: null });
  });

  it('nennt Bewegungen, die noch in keinem Export stehen, und kennzeichnet Geschätztes', async () => {
    const { create } = setup(WealthPlaces);
    const fixture = create();
    fixture.componentRef.setInput('view', { ...view([position({ name: 'Welt-ETF', class: 'Securities', basis: 'Estimated', quantity: null, valueEur: 100 })], [place({})]), openMoves: [{ accountId: 'a', account: 'Depot', count: 3, amountEur: -245.3, since: '2026-12-12' }] });
    await fixture.whenStable();
    expect(text(fixture, 'places-open')).toContain('3 Bewegungen seit 12.12.2026');
    expect(text(fixture, 'places-open')).toContain('245');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('geschätzter Sparplan');
  });

  it('zeigt Orte mit Wert, nennt leere Konten darunter und führt mit nur einem Posten direkt zum Konto', async () => {
    const { create } = setup(WealthPlaces);
    const fixture = create();
    fixture.componentRef.setInput('view', view([position({ quantity: 0.5 })], [place({}), place({ accountId: 'c', account: 'Leer', source: 'Bookings', atUtc: null, lastBookingUtc: null })]));
    await fixture.whenStable();
    expect(text(fixture, 'place-Börse')).toMatch(/Börse ?live ?600 € ?100 %/);
    expect(el(fixture, 'place-account')!.getAttribute('href')).toBe('/konten?konto=a');
    expect(text(fixture, 'places-empty')).toContain('1 Konto ohne Bestand');
    expect(text(fixture, 'places-empty')).toContain('Verbinden');
    expect(text(fixture, 'places-live')).toContain('100 % davon');
  });
});
