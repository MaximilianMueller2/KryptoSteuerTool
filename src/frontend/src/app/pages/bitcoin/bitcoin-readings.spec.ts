import {
  align, allTimeHigh, biggestCluster, fearLabel, liquidationReading, multiplierReading, piReading, rainbowBand, rainbowEdge, rateReading, supportReading,
  theoryReading, averagesReading, balancedLows, balancedReading, ratioTo,
} from './bitcoin-readings';
import { bitcoinView } from './testing';

describe('Bitcoin in Worten', () => {
  const view = bitcoinView();

  it('nennt die Lage zu den Durchschnitten', () => {
    expect(averagesReading(view, [{ name: '50-Day MA', values: [80000] }, { name: '200-Day MA', values: [125000] }, { name: '200-Week MA', values: [null] }])).toBe('Der Kurs liegt über 50-Day MA (+25,0 %) und unter 200-Day MA (−20,0 %).');
    expect(averagesReading(view, [])).toContain('Wähle');
    expect(balancedReading(view, ratioTo(view, view.lines.balanced))).toMatch(/^Bitcoin kostet das 1,25-Fache des Balanced Price\. Günstiger/);
    expect(balancedLows(view, ratioTo(view, view.lines.balanced))).toBe('Die letzten Tiefs lagen 2025 beim 1,25-fachen.');
    expect(supportReading(view)).toContain('über dem Band');
    expect(multiplierReading(view)).toContain('zwischen beiden Linien');
    expect(multiplierReading(bitcoinView({ price: { usd: 50000, eur: null, change24h: null, atUtc: '' } }))).toContain('37,4 % unter dem 2-Year MA');
  });

  it('sagt, ob das Pi-Cycle-Signal aktiv ist', () => {
    expect(piReading(view)).toBe('Kein Signal: Die schnelle Linie liegt 20,0 % unter der langsamen. Zuletzt gekreuzt am 12.04.2025.');
    const crossed = bitcoinView();
    crossed.lines.pi350x2 = crossed.lines.day50.map((v) => (v === null ? null : v * 0.9));
    expect(piReading(crossed)).toContain('Top-Signal ist aktiv');
  });

  it('nennt Zinsband und letzte Änderung', () => {
    expect(rateReading(view)).toBe('Aktuell 3,50 % bis 3,75 %. Letzte Änderung am 10.12.2026: gesenkt um 0,25 Prozentpunkte.');
  });

  it('ordnet den Zeitraum der Zyklustheorie zeitlich ein', () => {
    expect(theoryReading(view)).toBe('Nach dem Muster bisheriger Zyklen fällt das Cycle Low in die Zeit von Okt. 2026 bis Nov. 2026. Dieser Zeitraum ist vorbei.');
    const open = bitcoinView();
    open.extremes[1] = { day: '2026-10-08', price: 55000, isTop: false, confirmed: false };
    expect(theoryReading(open)).toContain('Das bisherige Low lag am 08.10.2026 bei 55.000 $.');
  });

  it('findet Band, Hoch und Stimmung', () => {
    const i = view.closes.length - 1;
    expect(rainbowEdge(view, 0, i + 1)[i]).toBeLessThan(rainbowEdge(view, 9, i + 1)[i]);
    expect(rainbowBand(bitcoinView({ closes: [1e-9] }), 0)).toBe('Fire Sale');
    expect(rainbowBand(bitcoinView({ closes: [1e9] }), 0)).toBe('Maximum Bubble');
    expect(allTimeHigh(bitcoinView({ closes: [1, 200000, 100000] })).drop).toBe(-50);
    expect([10, 30, 50, 60, 90].map(fearLabel)).toEqual(['Extreme Fear', 'Fear', 'Neutral', 'Greed', 'Extreme Greed']);
  });

  it('legt Tageswerte auf den gemeinsamen Index', () => {
    const rates = align(view, view.fedRate, true);
    expect(rates[0]).toBe(0.25);
    expect(rates[rates.length - 1]).toBe(3.75);
    expect(align(view, view.fearGreed).filter((v) => v !== null)).toEqual([30, 22]);
  });

  it('fasst benachbarte Liquidationsstufen zusammen', () => {
    const levels = [
      { from: 90, to: 91, longUsd: 5e6, shortUsd: 0 }, { from: 91, to: 92, longUsd: 6e6, shortUsd: 0 },
      { from: 95, to: 96, longUsd: 7e6, shortUsd: 0 }, { from: 110, to: 111, longUsd: 0, shortUsd: 2e6 },
    ];
    expect(biggestCluster(levels, 'longUsd')).toEqual({ from: 90, to: 92, usd: 11e6 });
    expect(liquidationReading({ price: 100, fromUtc: '', toUtc: '', levels, leverages: [], phase: null, targets: [] }))
      .toBe('Größte Ansammlung unter dem Kurs um 91,00 $ (rund 11 Mio. $) und über dem Kurs um 111 $ (rund 2 Mio. $).');
  });
});
