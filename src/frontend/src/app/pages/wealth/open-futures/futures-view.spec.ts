import { FuturesAccount, OpenPosition } from '../../../core/api/wealth-api';
import { marketName, totalsOf } from './futures-view';

const position = (o: Partial<OpenPosition>): OpenPosition => ({
  market: 'BTCUSDT', long: true, coin: 'USDT', size: 1, margin: 10, marginEur: 9, leverage: 5, entryPrice: 1, markPrice: 1, result: 1, resultEur: 1, ...o,
});
const account = (positions: OpenPosition[] | null): FuturesAccount => ({ accountId: 'a', account: 'Börse', connected: true, positions });

describe('Offene Futures', () => {
  it('trennt den Markt nur, wenn die Sicherheit am Ende steht', () => {
    expect([marketName('BTCUSDT', 'USDT'), marketName('ETH-USDC', 'USDC'), marketName('BTCUSD', 'BTC'), marketName('USDT', 'USDT')]).toEqual(['BTC/USDT', 'ETH/USDC', 'BTCUSD', 'USDT']);
  });

  it('nennt keine Summe, solange ein Kurs fehlt', () => {
    expect(totalsOf([account([position({}), position({ marginEur: 1, resultEur: -4 })])])).toEqual({ marginEur: 10, resultEur: -3 });
    expect(totalsOf([account([position({}), position({ resultEur: null })])])).toEqual({ marginEur: 18, resultEur: null });
    expect(totalsOf([account(null)])).toEqual({ marginEur: null, resultEur: null });
  });
});
