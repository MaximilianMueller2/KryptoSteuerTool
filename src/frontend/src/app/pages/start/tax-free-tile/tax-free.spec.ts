import { Holding } from '../../../core/api/models';
import { detailsOf, taxFree } from './tax-free';

const now = Date.parse('2026-12-28T00:00:00Z');
const holding = (asset: string, quantity: number, free: number, next: string, all: string, over: Partial<Holding> = {}): Holding => ({
  accountId: 'a', account: 'Börse', asset, quantity, costEur: 1, lots: 2, oldestAcquired: '2025-01-01', nextTaxFreeFrom: next, taxFreeQuantity: free, allTaxFreeFrom: all, open: false, ...over,
});

describe('Steuerfreier Anteil', () => {
  it('gewichtet nach Wert und nennt, was als Nächstes frei wird', () => {
    const f = taxFree([holding('AAA', 10, 5, '2026-01-01', '2027-03-01'), holding('BBB', 1, 0, '2027-02-01', '2027-06-01')], { AAA: 10, BBB: 100 }, now)!;
    expect(f.percent).toBe(25);
    expect(f.next).toEqual({ asset: 'BBB', day: '2027-02-01', all: false });
    expect(f.coins.map((c) => c.asset)).toEqual(['AAA', 'BBB']);
  });

  it('lässt Coins mit offenen Punkten und ohne Kurs aus der Zahl heraus', () => {
    const f = taxFree([holding('AAA', 1, 1, '2026-01-01', '2026-01-01'), holding('BBB', 1, 0, '2027-02-01', '2027-02-01', { open: true }), holding('CCC', 1, 0, '2027-04-01', '2027-04-01')], { AAA: 10, BBB: 100 }, now)!;
    expect(f.percent).toBe(100);
    expect(f.open.map((g) => g.asset)).toEqual(['BBB']);
    expect(f.next).toEqual({ asset: 'CCC', day: '2027-04-01', all: true });
  });

  it('nennt Reste nur als weitere', () => {
    const f = taxFree([holding('AAA', 1, 1, '2026-01-01', '2026-01-01'), holding('BBB', 1, 1, '2026-01-01', '2026-01-01')], { AAA: 1000, BBB: 0.2 }, now)!;
    expect([f.coins.map((c) => c.asset), f.more]).toEqual([['AAA'], 1]);
  });

  it('nennt zu einem einzelnen Coin Menge, Wert und die nächsten Tage, ohne Kurs keinen Wert', () => {
    const list = [holding('AAA', 10, 5, '2027-02-01', '2027-03-01')];
    const of = (prices: Record<string, number> | null) => detailsOf(taxFree(list, prices, now)!.coins[0], now).map((d) => `${d.label}: ${d.value}`);
    expect(of({ AAA: 10 })).toEqual(['Bestand: 10, 100 €', 'Länger als ein Jahr: 5', 'Nächster Teil ab: 01.02.2027', 'Alles ab: 01.03.2027']);
    expect(of(null)[0]).toBe('Bestand: 10');
  });

  it('erfindet ohne Kurse keinen Anteil und ohne Bestand nichts', () => {
    expect(taxFree([holding('AAA', 1, 1, '2026-01-01', '2026-01-01')], null, now)!.percent).toBeNull();
    expect(taxFree([], null, now)).toBeNull();
  });
});
