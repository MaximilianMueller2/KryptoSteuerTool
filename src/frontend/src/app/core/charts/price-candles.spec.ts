import { candleSize, candlesOf } from './price-candles';

const all = { from: 0, to: 100 };

describe('candlesOf', () => {
  it('beginnt jede Kerze mit dem Schluss davor und endet mit dem eigenen', () => {
    expect(candlesOf([10, 12, 9], all, 1, '2027-01-04')).toEqual([
      { from: 0, to: 1, open: 10, high: 10, low: 10, close: 10 }, { from: 1, to: 2, open: 10, high: 12, low: 10, close: 12 }, { from: 2, to: 3, open: 12, high: 12, low: 9, close: 9 },
    ]);
  });

  it('fasst Wochen ab Montag zusammen', () => {
    // 01.01.2027 ist ein Freitag, der erste Montag der vierte Tag danach.
    const bars = candlesOf([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11], all, 7, '2027-01-01');
    expect(bars.map((b) => [b.from, b.open, b.close])).toEqual([[-4, 1, 3], [3, 3, 10], [10, 10, 11]]);
  });

  it('zeigt an Tagen ohne neuen Kurs keine Kerze', () => {
    expect(candlesOf([10, 12, 12, 12, 11], all, 1, null).map((b) => b.from)).toEqual([0, 1, 4]);
    expect(candlesOf([10, null, 12], all, 1, null).map((b) => [b.from, b.open])).toEqual([[0, 10], [2, 10]]);
  });

  it('nimmt die echten Ausschläge eines Tages im Maßstab der Reihe', () => {
    const range = { start: '2027-01-03', high: [9, 1.1, 1.2], low: [9, 0.9, null], provider: 'Binance', website: 'https://x.example' };
    const [first, second, third] = candlesOf([100, 200, 210], all, 1, '2027-01-04', range);
    expect([first.high, first.low]).toEqual([expect.closeTo(110), 90]);
    expect([second.high, second.low]).toEqual([240, 100]);
    expect([third.high, third.low]).toEqual([210, 200]);
  });

  it('erfindet vor dem ersten und hinter dem letzten Kurs nichts', () => {
    expect(candlesOf([null, null, 5], all, 1, null)).toEqual([{ from: 2, to: 3, open: 5, high: 5, low: 5, close: 5 }]);
    expect(candlesOf([], all, 7, null)).toEqual([]);
  });

  it('springt beim Verschieben des Ausschnitts nicht', () => {
    const values = Array.from({ length: 60 }, (_, i) => i + 1);
    expect(candlesOf(values, { from: 20, to: 40 }, 7, '2027-01-01')).toEqual(candlesOf(values, all, 7, '2027-01-01').filter((b) => b.to > 20 && b.from <= 40));
  });
});

it('wählt die kürzeste Kerze, die noch lesbar ist', () => {
  expect([candleSize(90, 900, 5), candleSize(365, 900, 5), candleSize(1460, 900, 5), candleSize(50_000, 300, 5)]).toEqual([1, 7, 14, 364]);
});
