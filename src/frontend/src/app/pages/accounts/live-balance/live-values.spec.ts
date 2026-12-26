import { withLive } from './live-values';

describe('laufende Kurse der Kontostände', () => {
  it('rechnet Guthaben nach, ohne unbekannte Coins als 0 zu zählen', () => {
    const items = [{ asset: 'BTC', amount: 2, eurPrice: 10, eurValue: 20 }, { asset: 'ZZZ', amount: 1, eurPrice: null, eurValue: null }];
    const account = { accountId: 'a', atUtc: '', error: null, items, totalEur: 20, withoutPrice: ['ZZZ'] };
    const now = withLive({ pricesAtUtc: 'alt', eurPrices: { BTC: 10, ETH: 5 }, accounts: [account] }, { atUtc: 'neu', eurPrices: { BTC: 11 } });
    expect(now.accounts[0]).toMatchObject({ totalEur: 22, withoutPrice: ['ZZZ'] });
    expect(now.eurPrices).toEqual({ BTC: 11, ETH: 5 });
  });
});
