import {
  align, allTimeHigh, biggestCluster, fearLabel, fromIndex, liquidationReading, multiplierReading, piReading, rainbowBand, rainbowEdge, rateReading, supportReading,
  theoryReading, trendReading,
} from './bitcoin-readings';
import { bitcoinView } from './testing';

describe('Bitcoin in Worten', () => {
  const view = bitcoinView();

  it('nennt die Lage zu den Durchschnitten', () => {
    expect(trendReading(view)).toBe('Der Kurs liegt 25,1 % über dem 200-Tage-Schnitt und 25,1 % über dem 200-Wochen-Schnitt.');
    expect(supportReading(view)).toContain('über dem Band');
    expect(multiplierReading(view)).toContain('zwischen beiden Linien');
    expect(multiplierReading(bitcoinView({ price: { usd: 50000, eur: null, change24h: null, atUtc: '' } }))).toContain('37,4 % unter dem 2-Jahres-Schnitt');
  });

  it('sagt, ob das Pi-Cycle-Signal aktiv ist', () => {
    expect(piReading(view)).toBe('Kein Signal: Die schnelle Linie liegt 20,0 % unter der langsamen. Zuletzt gekreuzt am 12.04.2025.');
    const crossed = bitcoinView();
    crossed.lines.pi350x2 = crossed.lines.day50.map((v) => (v === null ? null : v * 0.9));
    expect(piReading(crossed)).toContain('Signal für ein Hoch ist aktiv');
  });

  it('nennt Zinsband und letzte Änderung', () => {
    expect(rateReading(view)).toBe('Aktuell 3,50 % bis 3,75 %. Letzte Änderung am 10.12.2026: gesenkt um 0,25 Prozentpunkte.');
  });

  it('ordnet das Fenster der Zyklustheorie zeitlich ein', () => {
    expect(theoryReading(view)).toBe('Nach dem Muster bisheriger Zyklen läge das nächste Tief von Okt. 2026 bis Nov. 2026. Das Fenster ist vorbei.');
    const open = bitcoinView();
    open.extremes[1] = { day: '2026-10-08', price: 55000, isTop: false, confirmed: false };
    expect(theoryReading(open)).toContain('Das bisherige Tief lag am 08.10.2026 bei 55.000 $.');
  });

  it('findet Band, Hoch und Stimmung', () => {
    const i = view.closes.length - 1;
    expect(rainbowEdge(view, 0, i + 1)[i]).toBeLessThan(rainbowEdge(view, 9, i + 1)[i]);
    expect(rainbowBand(bitcoinView({ closes: [1e-9] }), 0)).toBe('Ausverkauf');
    expect(rainbowBand(bitcoinView({ closes: [1e9] }), 0)).toBe('Blase');
    expect(allTimeHigh(bitcoinView({ closes: [1, 200000, 100000] })).drop).toBe(-50);
    expect([10, 30, 50, 60, 90].map(fearLabel)).toEqual(['Extreme Angst', 'Angst', 'Neutral', 'Gier', 'Extreme Gier']);
  });

  it('legt Tageswerte auf den gemeinsamen Index', () => {
    const rates = align(view, view.fedRate, true);
    expect(rates[0]).toBe(0.25);
    expect(rates[rates.length - 1]).toBe(3.75);
    expect(align(view, view.fearGreed).filter((v) => v !== null)).toEqual([30, 22]);
    expect(fromIndex(view, '1')).toBe(799 - 365);
    expect(fromIndex(view, '4')).toBe(0);
  });

  it('fasst benachbarte Liquidationsstufen zusammen', () => {
    const levels = [
      { from: 90, to: 91, longUsd: 5e6, shortUsd: 0 }, { from: 91, to: 92, longUsd: 6e6, shortUsd: 0 },
      { from: 95, to: 96, longUsd: 7e6, shortUsd: 0 }, { from: 110, to: 111, longUsd: 0, shortUsd: 2e6 },
    ];
    expect(biggestCluster(levels, 'longUsd')).toEqual({ from: 90, to: 92, usd: 11e6 });
    expect(liquidationReading({ price: 100, fromUtc: '', toUtc: '', levels, leverages: [] }))
      .toBe('Größte Ansammlung unter dem Kurs um 91,00 $ (rund 11 Mio. $) und über dem Kurs um 111 $ (rund 2 Mio. $).');
  });
});
