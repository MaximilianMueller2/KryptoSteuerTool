import { CHARTS, recessions } from './market-charts';
import { AREAS, average, change, contradicts, daily, evidenceText, drivers, indexed, overall, score, verdict } from './market-readings';
import { MarketSignal } from '../../core/api/market-api';
import { marketView, signalOf } from './testing';

describe('Aussagen des Markt-Bereichs', () => {
  it('hält Werte bis zum nächsten, aber nie über den letzten bekannten Tag hinaus', () => {
    expect(daily({ days: [1, 4], values: [5, 7] })).toEqual([null, 5, 5, 5, 7]);
    expect(daily({ days: [1, 4], values: [5, 7] }, false)).toEqual([null, 5, null, null, 7]);
    expect(daily(undefined)).toEqual([]);
  });

  it('rechnet Veränderungen und Vergleichswerte ohne fehlende Tage zu erfinden', () => {
    expect(change([null, 5, 6, 8], 2)).toEqual([null, null, null, 3]);
    expect(indexed([null, 50, 75], 1)).toEqual([null, 100, 150]);
    expect(indexed([null, 50], 0)).toEqual([]);
  });

  it('mittelt über Tage und wartet, bis genug da sind', () => {
    expect(average([1, 3, null, 5, 7], 2)).toEqual([null, 2, null, 5, 6]);
  });

  it('nennt zur Geschichte immer, wie viele Phasen dahinterstehen', () => {
    const base = { days: 90, upShare: 0.7, usualShare: 0.6, episodes: 9, stable: true };
    expect(evidenceText(base)).toBe('In ähnlicher Lage stand Bitcoin 90 Tage später in 70 % der Fälle höher, üblich sind 60 %. Grundlage: 9 frühere Phasen.');
    expect(evidenceText({ ...base, stable: false, episodes: 1 })).toContain('nur eine frühere Phase; früher und zuletzt war der Zusammenhang gegensätzlich.');
    expect(evidenceText({ ...base, upShare: 0.62 })).toContain('kaum einen Unterschied');
  });

  it('weist auf einen Widerspruch nur hin, wenn die Geschichte deutlich und beständig dagegen spricht', () => {
    const evidence = { days: 90, upShare: 0.42, usualShare: 0.6, episodes: 7, stable: true };
    expect(contradicts(signalOf({ tone: 1, evidence }))).toBe(true);
    expect(contradicts(signalOf({ tone: -1, evidence }))).toBe(false);
    expect(contradicts(signalOf({ tone: 1, evidence: { ...evidence, stable: false } }))).toBe(false);
    expect(contradicts(signalOf({ tone: null, evidence }))).toBe(false);
  });

  it('mittelt die Lage je Bereich, damit viele Kennzahlen eines Bereichs nicht überwiegen', () => {
    const at = (area: MarketSignal['area'], position: number) => signalOf({ area, scale: { position, bad: null, good: null } });
    expect(score([at('money', 0.5), at('money', -0.1), signalOf({ scale: null, tone: null })])).toBeCloseTo(0.2);
    expect(score([signalOf({ scale: null, tone: null })])).toBeNull();
    expect(overall([at('money', 1), at('money', 1), at('money', 1), at('mood', -1)])).toBe(0);
    expect(overall([])).toBeNull();
    expect([0.7, 0.2, 0.1, -0.2, -0.9].map((v) => verdict(v).word)).toEqual(['bullish', 'eher bullish', 'gemischt', 'eher bearish', 'bearish']);
  });

  it('nennt die stärksten Kennzahlen je Richtung zuerst', () => {
    const named = (name: string, tone: -1 | 0 | 1, position: number) => signalOf({ name, tone, scale: { position, bad: null, good: null } });
    expect(drivers([named('A', 1, 0.4), named('B', 1, 0.9), named('C', -1, -0.5), named('D', 0, 0.1)])).toEqual({ helps: ['B', 'A'], hurts: ['C'] });
  });

  it('findet den Beginn einer Rezession', () => {
    expect(recessions(marketView())).toEqual([{ index: 31, label: 'Rezession ab 2000' }]);
  });

  it('ordnet jedes Schaubild einem Bereich zu', () => {
    const areas = AREAS.map((a) => a.id);
    expect(CHARTS.every((c) => areas.includes(c.area))).toBe(true);
    expect(new Set(CHARTS.map((c) => c.id)).size).toBe(CHARTS.length);
  });
});
