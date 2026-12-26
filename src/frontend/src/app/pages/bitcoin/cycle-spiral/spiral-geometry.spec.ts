import { bitcoinView } from '../testing';
import { SpiralGeometry, angleOf, polar } from './spiral-geometry';
import { dayNumber } from '../../../core/charts/scales';

describe('Zyklus-Spirale', () => {
  it('dreht sich in vier Jahren einmal, 2009 und 2025 stehen oben', () => {
    const quarter = (day: string) => ((angleOf(dayNumber(day)) / (2 * Math.PI)) % 1) * 4;
    expect(quarter('2009-01-01')).toBe(0);
    expect(quarter('2025-01-01')).toBeCloseTo(0, 2);
    expect(quarter('2026-01-01')).toBeCloseTo(1, 1);
    expect(quarter('2026-12-26')).toBeCloseTo(1.98, 1);
    expect(polar(Math.PI / 2, 100)).toEqual({ x: 600, y: expect.closeTo(500, 6) });
  });

  it('zeichnet höhere Kurse weiter außen und fasst gleiche Farben zusammen', () => {
    const view = bitcoinView();
    view.lines.strength = view.closes.map((_, i) => (i < 100 ? null : i < 400 ? -2 : 2));
    const g = new SpiralGeometry(view);
    expect(g.radius(100000)).toBeGreaterThan(g.radius(10000));
    expect(g.segments().map((s) => s.color)).toEqual([null, 0, 8]);
    expect(g.rings().map((r) => r.exp)).toEqual([-1, 0, 1, 2, 3, 4, 5]);
  });

  it('trennt die Umdrehungen und zeichnet jeden Tag genau einmal', () => {
    const turns = new SpiralGeometry(bitcoinView()).turns();
    expect(turns.map((t) => [t.from, t.to, t.current])).toEqual([[2021, 2024, false], [2025, 2028, true]]);
  });

  it('findet den Tag unter dem Zeiger', () => {
    const g = new SpiralGeometry(bitcoinView());
    const p = g.at(500);
    expect(g.nearest(p.x + 0.1, p.y)?.index).toBe(500);
    expect(g.nearest(500, 500)).toBeNull();
  });
});
