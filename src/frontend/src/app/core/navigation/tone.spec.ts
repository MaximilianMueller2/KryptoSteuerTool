import type { MarketWorld } from '../api/market-api';
import { classScore, verdict } from './tone';

describe('Lage einer Anlageklasse', () => {
  const world = (id: MarketWorld['id'], score: number | null) => ({ id, score }) as MarketWorld;

  it('mittelt die Märkte, zu denen es Daten gibt', () => {
    const worlds = [world('bitcoin', 0.4), world('og', -1), world('alts', null), world('stocks', 0.6)];
    expect(classScore(worlds, { worlds: ['bitcoin', 'og', 'alts'] })).toBeCloseTo(-0.3);
    expect(classScore(worlds, { worlds: ['stocks'] })).toBe(0.6);
    expect(classScore(worlds, { worlds: ['commodities'] })).toBeNull();
  });

  it('nennt sie beim Namen', () => {
    expect([0.6, 0.2, 0.1, -0.3, -0.8].map((v) => verdict(v).word)).toEqual(['bullish', 'eher bullish', 'gemischt', 'eher bearish', 'bearish']);
  });
});
