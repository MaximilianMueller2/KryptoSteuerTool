import { beatsChance, chance, gain, horizonName, move, patternSummary, rangeReading, roughUsd, waveReading, waveRecord } from './forecast-readings';
import { forecastView, patternOf, waveOf } from './testing';

const plain = (text: string) => text.replaceAll('\u00a0', ' ');

describe('Deutungen der Prognose', () => {
  it('nennt an den Rändern keine Gewissheit', () => {
    expect([0, 0.004, 0.5, 0.999, 1].map(chance)).toEqual(['unter 1 %', 'unter 1 %', '50 %', 'über 99 %', 'über 99 %']);
  });

  it('rundet Kurse auf drei Stellen', () => {
    expect([49428.11, 124824, 612.4].map((v) => plain(roughUsd(v)))).toEqual(['49.400 $', '125.000 $', '612 $']);
  });

  it('benennt Zeiträume, Veränderungen und Spannen', () => {
    expect([30, 365, 1460].map((d) => horizonName(d))).toEqual(['30 Tagen', '1 Jahr', '4 Jahren']);
    expect([90, 730].map((d) => horizonName(d, false))).toEqual(['90 Tage', '2 Jahre']);
    expect([move(177, 50), move(20, 50)].map(plain)).toEqual(['+254 %', '−60 %']);
    expect(plain(rangeReading(forecastView().outlook.models[0].horizons[1], 100, 400))).toBe('In 1 Jahr liegt der Kurs mit 80 % Wahrscheinlichkeit zwischen 100 $ und 400 $. Die Chance, dass er höher steht als heute, beträgt 55 %.');
  });

  it('vergleicht den Fehler der Mischung mit der Rechnung ohne Zyklus', () => {
    expect(gain(forecastView().outlook.comparison!)).toBeCloseTo(0.155, 3);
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
