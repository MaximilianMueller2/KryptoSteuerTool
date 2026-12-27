import { WealthPosition, WealthView } from '../../../core/api/wealth-api';
import { assignSlots, holdingsOf, split } from './slices';

const position = (over: Partial<WealthPosition>): WealthPosition => ({
  class: 'Crypto', name: 'Bitcoin', symbol: 'BTC', accountId: 'a1', account: 'Börse', quantity: 1, priceEur: 1, valueEur: 600, valuedOn: null, costEur: null,
  basis: 'Exchange', uncertain: false, assetId: 'x1', possessionId: null, coin: null, coinPerUnit: null, ...over,
});
const view: WealthView = {
  atUtc: '2026-12-28T10:00:00Z', totalEur: 0, cashHints: [], problems: [],
  groups: [
    { class: 'Crypto', valueEur: 0, withoutValue: ['ZZZ'], positions: [position({}), position({ accountId: 'a2', basis: 'Bookings', valueEur: 200 }), position({ name: 'ZZZ', symbol: 'ZZZ', valueEur: null })] },
    { class: 'Securities', valueEur: 0, withoutValue: [], positions: [
      position({ class: 'Securities', name: 'Weltweiter Aktienfonds', symbol: 'IE0', valueEur: 100 }), position({ class: 'Securities', name: 'Weltweiter Aktienfonds', symbol: 'IE0', accountId: 'a2', valueEur: 50 })] },
    { class: 'Metals', valueEur: 0, withoutValue: [], positions: [position({ class: 'Metals', name: 'Gold', symbol: null, basis: 'Manual', possessionId: 'p1', valueEur: 50 })] },
    { class: 'Debt', valueEur: 0, withoutValue: [], positions: [position({ class: 'Debt', name: 'Kredit', symbol: null, basis: 'Manual', possessionId: 'p2', valueEur: 5000 })] },
  ],
};

describe('Teile des Kreisdiagramms', () => {
  it('fasst Konten zusammen und lässt Schulden und Unbekanntes weg', () => {
    expect(holdingsOf(view, 'all').map((h) => [h.name, h.short, h.value, h.share])).toEqual([['Bitcoin', 'BTC', 800, 80], ['Weltweiter Aktienfonds', 'Weltweiter…', 150, 15], ['Gold', 'Gold', 50, 5]]);
    expect(holdingsOf(view, 'Securities').map((h) => h.share)).toEqual([100]);
    expect(holdingsOf({ ...view, groups: [] }, 'all')).toEqual([]);
  });

  it('gibt sieben Teilen eine Farbe, der Rest wird zusammengefasst', () => {
    const nine = Array.from({ length: 9 }, (_, i) => ({ key: `${i}`, name: '', short: '', value: 1, share: 1 }));
    expect(split(nine).main.length).toBe(7);
    expect(split(nine).rest.map((h) => h.key)).toEqual(['7', '8']);
  });

  it('behält die Farbe eines Teils bei neuer Reihenfolge und nach einem Wechsel des Bereichs', () => {
    const first = assignSlots(['a', 'b', 'c'], new Map());
    expect([...first]).toEqual([['a', 0], ['b', 1], ['c', 2]]);
    expect(assignSlots(['b', 'a', 'd'], first).get('b')).toBe(1);
    expect(assignSlots(['b', 'a', 'd'], first).get('d')).toBe(2);
    const other = assignSlots(['c', 'x'], first);
    expect([other.get('c'), other.get('x')]).toEqual([2, 0]);
    expect(assignSlots(['a', 'b', 'c'], other).get('a')).toBe(0);
  });
});
