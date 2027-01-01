import { MarketSource } from '../../../core/api/market-api';
import { gapsOf } from './source-topics';

const source = (change: Partial<MarketSource>): MarketSource => ({
  id: 'usda-reserves', provider: 'USDA', website: 'https://x.example', checkedAtUtc: '2027-01-01T18:42:00Z', error: 'Nicht erreichbar', outdated: true, ...change,
});

describe('gapsOf', () => {
  it('sagt, was fehlt, und nicht nur, wer nicht antwortet', () => {
    expect(gapsOf([source({})])[0]).toMatchObject({ what: 'Vorräte an Getreide, Soja, Kaffee und Zucker', provider: 'USDA', reason: 'Nicht erreichbar' });
  });

  it('nennt auf jeder Seite nur, was sie betrifft', () => {
    const all = [source({}), source({ id: 'altcoins', provider: 'Coin Metrics' })];
    expect(gapsOf(all, 'crypto').map((g) => g.provider)).toEqual(['Coin Metrics']);
    expect(gapsOf(all, 'commodities').map((g) => g.provider)).toEqual(['USDA']);
    expect(gapsOf(all)).toHaveLength(2);
  });

  it('schweigt bei einer kurzen Störung, weil die Werte noch aktuell sind', () => {
    expect(gapsOf([source({ outdated: false }), source({ error: null })])).toEqual([]);
  });

  it('fasst viele Fonds derselben Quelle zusammen', () => {
    const gaps = gapsOf([source({ id: 'ewg', provider: 'iShares' }), source({ id: 'dax', provider: 'iShares', checking: true }), source({ id: 'ewj', provider: 'iShares' })]);
    expect(gaps).toHaveLength(1);
    expect(gaps[0]).toMatchObject({ what: 'Kurse einzelner Aktienmärkte', checking: true });
  });
});
