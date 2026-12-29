import { Account, AccountLedgerStatus, Connection } from '../../core/api/models';
import { WealthPosition, WealthView } from '../../core/api/wealth-api';
import { categoriesOf } from './account-categories';

const account = (id: string, type: Account['type'], over: Partial<Account> = {}) => ({ id, name: id, type, platform: id, country: 'DE', subAccount: null, identifier: '1', ...over }) as Account;
const position = (over: Partial<WealthPosition>): WealthPosition => ({
  class: 'Crypto', name: 'x', symbol: null, accountId: null, account: null, quantity: null, priceEur: null, valueEur: 1, valuedOn: null, costEur: null, basis: 'Bookings', uncertain: false, assetId: null, possessionId: null, coin: null, coinPerUnit: null, ...over,
});
const wealth = (...positions: WealthPosition[]): WealthView => ({ atUtc: '', totalEur: 0, groups: [{ class: 'Crypto', valueEur: 0, positions, withoutValue: [] }], cashHints: [], problems: [] });
const manual = (cls: WealthPosition['class'], name: string, valueEur: number, over: Partial<WealthPosition> = {}) => position({ class: cls, name, valueEur, basis: 'Manual', possessionId: name, ...over });
const of = (accounts: Account[], w: WealthView | null = null, connections: Connection[] = [], ledger: AccountLedgerStatus[] = []) => categoriesOf(accounts, w, connections, ledger);

describe('Kategorien der Konten', () => {
  it('zeigt nur Kategorien, in denen etwas liegt, in fester Reihenfolge', () => {
    expect(of([])).toEqual([]);
    expect(of([account('Ledger', 'Wallet'), account('Bitget', 'Exchange'), account('Bybit', 'Exchange')]).map((c) => [c.id, c.accounts.map((a) => a.name)])).toEqual([['exchanges', ['Bitget', 'Bybit']], ['wallets', ['Ledger']]]);
    const all = of([account('TR', 'Broker'), account('Bitget', 'Exchange'), account('Ledger', 'Wallet')], wealth(manual('Metals', 'Gold', 5), manual('RealEstate', 'Wohnung', 4), manual('Cash', 'Tagesgeld', 3)));
    expect(all.map((c) => c.label)).toEqual(['Bankkonten', 'Broker', 'Kryptobörsen', 'Wallets', 'Immobilien', 'Weitere Vermögenswerte']);
  });

  it('ordnet selbst Eingetragenes ohne Konto seiner Kategorie zu', () => {
    const ids = (cls: WealthPosition['class']) => of([], wealth(manual(cls, 'A', 1))).map((c) => c.id);
    expect([ids('Cash'), ids('Securities'), ids('Crypto'), ids('RealEstate'), ids('Metals'), ids('Other'), ids('Debt')].flat()).toEqual(['banks', 'brokers', 'wallets', 'property', 'other', 'other', 'other']);
  });

  it('zählt Werte beim Konto, zu dem sie gehören, auch von Hand eingetragenes Guthaben', () => {
    const [brokers, exchanges, ...rest] = of([account('TR', 'Broker'), account('Bitget', 'Exchange')], wealth(
      position({ accountId: 'TR', class: 'Securities', valueEur: 100 }), manual('Cash', 'Guthaben', 50, { accountId: 'TR' }), position({ accountId: 'Bitget', valueEur: 7 }), position({ accountId: 'Bitget', valueEur: null }),
    ));
    expect(rest).toEqual([]);
    expect([brokers.valueEur, brokers.entries.length, brokers.unpriced]).toEqual([150, 0, 0]);
    expect([exchanges.valueEur, exchanges.unpriced]).toEqual([7, 1]);
  });

  it('stellt Bankkonten und Bargeld zusammen', () => {
    const [banks] = of([account('Giro', 'Bank', { identifier: null, country: null })], wealth(position({ accountId: 'Giro', class: 'Cash', valueEur: 40 }), manual('Cash', 'Bargeld', 10)));
    expect([banks.id, banks.valueEur, banks.entries.length, banks.problems]).toEqual(['banks', 50, 1, []]);
  });

  it('nennt keinen Wert, solange keiner bekannt ist, statt 0 €', () => {
    expect(of([account('Bitget', 'Exchange')])[0].valueEur).toBeNull();
    expect(of([account('Bitget', 'Exchange')], wealth(position({ accountId: 'Bitget', valueEur: null })))[0].valueEur).toBeNull();
  });

  it('meldet auch zugeklappt, was nicht stimmt', () => {
    const connection = { accountId: 'Bitget', error: 'weg' } as Connection;
    const [c] = of([account('Bitget', 'Exchange'), account('Bybit', 'Exchange', { identifier: null }), account('Kraken', 'Exchange')], null, [connection], [{ accountId: 'Kraken', state: 'Gap' } as AccountLedgerStatus]);
    expect(c.problems).toEqual(['Abruf gestört: Bitget', 'Buchungen fehlen: Kraken', 'Angaben fehlen: Bybit']);
    expect(of([account('Bitvavo', 'Exchange')])[0].problems).toEqual([]);
  });
});
