import type { MarketWorld } from '../api/market-api';
import type { NavClass } from './areas';

export interface Verdict { word: string; tone: 'good' | 'neutral' | 'bad' }

/** Lage von -1 bis 1 in Worten. */
export function verdict(value: number): Verdict {
  if (Math.abs(value) < 0.15) return { word: 'gemischt', tone: 'neutral' };
  return { word: `${Math.abs(value) < 0.5 ? 'eher ' : ''}${value > 0 ? 'bullish' : 'bearish'}`, tone: value > 0 ? 'good' : 'bad' };
}

/** Lage einer Anlageklasse: Mittel ihrer Märkte, bei Krypto also aus Bitcoin, OG-Coins und Altcoins; `null` ohne Daten. */
export function classScore(worlds: readonly MarketWorld[], kind: Pick<NavClass, 'worlds'>): number | null {
  const scores = worlds.filter((w) => kind.worlds.includes(w.id) && w.score !== null).map((w) => w.score!);
  return scores.length ? scores.reduce((a, b) => a + b, 0) / scores.length : null;
}
