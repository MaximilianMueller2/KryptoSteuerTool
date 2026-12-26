import { beatsChance, chance, levelName, patternSummary, roughUsd, waveReading, waveRecord } from './forecast-readings';
import { patternOf, waveOf } from './testing';

const plain = (text: string) => text.replaceAll('\u00a0', ' ');

describe('Deutungen der Prognose', () => {
  it('nennt an den Rändern keine Gewissheit', () => {
    expect([0, 0.004, 0.5, 0.999, 1].map(chance)).toEqual(['unter 1 %', 'unter 1 %', '50 %', 'über 99 %', 'über 99 %']);
  });

  it('rundet Kurse auf drei Stellen', () => {
    expect([49428.11, 124824, 612.4].map((v) => plain(roughUsd(v)))).toEqual(['49.400 $', '125.000 $', '612 $']);
  });

  it('benennt Kursmarken, das bisherige Hoch eigens', () => {
    expect([2, 1.25, 0.75, 0.5, 2.53].map((factor) => levelName({ price: 1, factor, reached: [] }))).toEqual(['doppelt so hoch', '+25 %', '−25 %', 'halbiert', 'bisheriges Hoch']);
  });

  it('sagt bei Wellen Ziel, Grenze und Trefferquote im Vergleich zum Zufall', () => {
    expect(plain(waveReading(waveOf({ up: false, target: 40566, limit: 124824 })))).toBe('Nach dieser Zählung läuft gerade Welle 3 abwärts, mit 40.600 $ als Ziel. Steigt der Kurs über 125.000 $, war die Zählung falsch.');
    expect(waveRecord(waveOf())).toBe('Seit 2013 erreichte der Kurs in 17 von 20 solchen Lagen zuerst das Ziel. Bei reinem Zufall wären es etwa 12 gewesen. Bei so wenigen Fällen kann das auch Glück gewesen sein.');
    expect(waveRecord(waveOf({ cases: 0, hits: 0 }))).toContain('gab es seit 2013 noch nicht');
  });

  it('lobt ein Muster erst bei deutlichem Vorsprung und genügend Fällen', () => {
    expect(beatsChance(patternOf())).toBe(false);
    expect(beatsChance(patternOf({ cases: 4, right: 4 }))).toBe(false);
    expect(beatsChance(patternOf({ cases: 20, right: 17 }))).toBe(true);
    expect(patternSummary([patternOf()])).toContain('Keines dieser Muster');
    expect(patternSummary([patternOf({ cases: 20, right: 17 })])).toContain('nur: Golden Cross.');
  });
});
