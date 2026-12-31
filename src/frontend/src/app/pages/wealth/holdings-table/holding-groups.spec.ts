import { Holding } from '../../../core/api/models';
import { holdingGroups } from './holding-groups';

const holding = (o: Partial<Holding>): Holding => ({
  accountId: 'a', account: 'Kraken', asset: 'BTC', quantity: 1, costEur: 100, lots: 1, oldestAcquired: '2024-01-01', nextTaxFreeFrom: '2025-01-02',
  taxFreeQuantity: 1, allTaxFreeFrom: '2025-01-02', open: false, ...o,
});

describe('holdingGroups', () => {
  it('fasst einen Coin über mehrere Konten zusammen und sortiert nach Wert', () => {
    const groups = holdingGroups([holding({ asset: 'SOL', quantity: 0.3, taxFreeQuantity: 0.1 + 0.2 - 1e-12 }), holding({}), holding({ account: 'Bitvavo', quantity: 3, costEur: 50, taxFreeQuantity: 0, allTaxFreeFrom: '2026-06-11' })], { BTC: 10, SOL: 1 });

    expect(groups.map((g) => g.asset)).toEqual(['BTC', 'SOL']);
    expect(groups[0]).toMatchObject({ quantity: 4, costEur: 150, valueEur: 40, freePercent: 25, freeText: 'alles ab 11.06.2026' });
    expect(groups[1].freeText).toBe('alles steuerfrei');
  });

  it('nennt bei offenen Punkten kein Datum und ohne Kurs keinen Wert', () => {
    const [group] = holdingGroups([holding({ open: true })], {});
    expect(group).toMatchObject({ open: true, freeText: '', valueEur: null });
  });

  it('nimmt die Menge der Börse und sagt, wo die Buchungen abweichen', () => {
    const [less] = holdingGroups([holding({ quantity: 2, taxFreeQuantity: 1, booked: 10, inFutures: 1.5 }), holding({ quantity: 1, taxFreeQuantity: 0 })], { BTC: 1 });
    expect(less).toMatchObject({ quantity: 3, booked: 11, inFutures: 1.5, valueEur: 3, freeText: 'alles ab 02.01.2025' });
    const [more] = holdingGroups([holding({ quantity: 4, taxFreeQuantity: 1, booked: 1 })], null);
    expect(more).toMatchObject({ freePercent: 25, freeText: 'beim Rest fehlt der Kauf' });
    expect(holdingGroups([holding({ quantity: 0, taxFreeQuantity: 0, booked: 1 })], null)[0].freeText).toBe('nichts mehr da');
    expect(holdingGroups([holding({})], null)[0]).toMatchObject({ booked: null, inFutures: 0 });
  });
});
