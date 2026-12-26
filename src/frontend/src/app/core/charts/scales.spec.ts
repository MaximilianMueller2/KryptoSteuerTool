import { dateTicks, daysBetween, formatPrice, formatUsd, formatUsdShort, linearTicks, logTicks, thin } from './scales';

describe('Schaubild-Achsen', () => {
  it('rechnet Tage unabhängig von Zeitzone und Zeitumstellung', () => {
    expect(daysBetween('2026-03-28', '2026-03-30')).toBe(2);
    expect(daysBetween('2024-02-28', '2024-03-01')).toBe(2);
  });

  it('liefert runde Achsenwerte', () => {
    expect(linearTicks(0, 100, 4)).toEqual([0, 25, 50, 75, 100]);
    expect(logTicks(0.05, 120000)).toEqual([0.1, 1, 10, 100, 1000, 10000, 100000]);
    expect(logTicks(15000, 130000)).toEqual([20000, 50000, 100000]);
  });

  it('beschriftet lange Zeiträume mit Jahren und kurze mit Monaten', () => {
    expect(dateTicks('2020-06-01', 0, 1500, 6).map((t) => t.label)).toEqual(['2021', '2022', '2023', '2024']);
    expect(dateTicks('2026-01-15', 0, 100, 4).map((t) => t.label)).toEqual(['Feb. 2026', 'März 2026', 'Apr. 2026']);
  });

  it('beschriftet wenige Wochen mit Tagen', () => {
    expect(dateTicks('2026-12-01', 0, 9, 5).map((t) => t.label)).toEqual(['1. Dez.', '3. Dez.', '5. Dez.', '7. Dez.', '9. Dez.']);
    expect(dateTicks('2026-12-01', 10, 45, 6).map((t) => t.index)).toEqual([14, 21, 28, 35, 42]);
  });

  it('dünnt aus, ohne Spitzen zu verlieren', () => {
    const values = Array.from({ length: 1000 }, (_, i) => (i === 503 ? 99 : i % 7));
    const kept = thin(values, 0, 999, 100);
    expect(kept.length).toBeLessThanOrEqual(101);
    expect(kept).toContain(503);
    expect(kept[kept.length - 1]).toBe(999);
    expect(thin([null, null, 3], 0, 2, 100)).toEqual([2]);
  });

  it('schreibt Beträge auf Deutsch', () => {
    expect(formatUsd(84250.4)).toBe('84.250 $');
    expect(formatUsd(0.081)).toBe('0,08 $');
    expect(formatUsdShort(100000)).toBe('100 Tsd. $');
    expect(formatUsdShort(1_250_000_000)).toBe('1,25 Mrd. $');
    expect(formatUsdShort(5000)).toBe('5.000 $');
  });

  it('behält bei kleinen Coin-Kursen vier gültige Stellen', () => {
    expect([49907.2, 61.37, 0.80094, 0.0000038512].map((v) => formatPrice(v).replace('\u00a0', ' '))).toEqual(['49.907 $', '61,37 $', '0,8009 $', '0,000003851 $']);
  });
});
