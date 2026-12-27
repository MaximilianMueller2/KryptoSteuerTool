import { chance, driverState, gain, horizonName, longChance, move, rangeReading, roughUsd, waveReading, waveRecord, zoneName } from './forecast-readings';
import { forecastView, waveOf } from './testing';

const plain = (text: string) => text.replaceAll('\u00a0', ' ');

describe('Deutungen der Prognose', () => {
  it('nennt an den Rändern keine Gewissheit', () => {
    expect([0, 0.004, 0.5, 0.999, 1].map(chance)).toEqual(['unter 1 %', 'unter 1 %', '50 %', 'über 99 %', 'über 99 %']);
  });

  it('rundet Kurse auf drei Stellen', () => {
    expect([49428.11, 124824, 612.4, 0.80531, 0.0000031823].map((v) => plain(roughUsd(v)))).toEqual(['49.400 $', '125.000 $', '612 $', '0,805 $', '0,00000318 $']);
  });

  it('benennt Zeiträume, Veränderungen und Spannen', () => {
    expect([7, 30, 60, 270, 365, 1460].map((d) => horizonName(d))).toEqual(['7 Tagen', '1 Monat', '2 Monaten', '9 Monaten', '1 Jahr', '4 Jahren']);
    expect([90, 730].map((d) => horizonName(d, false))).toEqual(['3 Monate', '2 Jahre']);
    expect([move(177, 50), move(20, 50)].map(plain)).toEqual(['+254 %', '−60 %']);
    expect(plain(rangeReading(forecastView().outlook.models[0].horizons[1], [150, 300], [100, 400]))).toBe('In 1 Jahr steht der Kurs am ehesten zwischen 150 $ und 300 $ (50 %), mit 80 % Wahrscheinlichkeit zwischen 100 $ und 400 $. Die Chance auf einen höheren Kurs als heute beträgt 55 %.');
    expect([longChance(0.98), longChance(0.02), longChance(0.6)].map(plain)).toEqual(['über 95 %', 'unter 5 %', '60 %']);
  });

  it('benennt Kaufstufen und ihre Rate', () => {
    expect([zoneName(49442, 68811), zoneName(null, 49442)].map(plain)).toEqual(['49.400 $ bis 68.800 $', 'unter 49.400 $']);
  });

  it('nennt den Stand eines Einflusses in einem Wort', () => {
    expect([1.2, -0.2, -0.5, null].map((s) => driverState(s)?.name)).toEqual(['bullish', 'neutral', 'bearish', undefined]);
  });

  it('vergleicht den Fehler mit einer Rechnung nur aus der Schwankung', () => {
    expect(gain(forecastView().outlook.comparison!, 'mix')).toBeCloseTo(0.285, 3);
    expect(gain(forecastView().outlook.comparison!, 'walk')).toBeCloseTo(0.154, 3);
  });

  it('sagt bei Wellen Ziel, Grenze und Trefferquote im Vergleich zum Zufall', () => {
    expect(plain(waveReading(waveOf({ up: false, target: 40566, limit: 124824 })))).toBe('Nach dieser Zählung läuft gerade Welle 3 abwärts, mit 40.600 $ als Ziel. Steigt der Kurs über 125.000 $, war die Zählung falsch.');
    expect(waveRecord(waveOf(), 2013)).toBe('Seit 2013 erreichte der Kurs in 17 von 20 solchen Lagen zuerst das Ziel. Bei reinem Zufall wären es etwa 12 gewesen. Bei so wenigen Fällen kann das auch Glück gewesen sein.');
    expect(waveRecord(waveOf({ cases: 0, hits: 0 }), 2013)).toContain('gab es seit 2013 noch nicht');
  });
});
