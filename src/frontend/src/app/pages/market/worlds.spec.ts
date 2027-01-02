import { chartOf, contextOf, currentPrice, ounceNote, gaps, headline, ranking, signedPercent, standOf } from './worlds';
import { assetOf, driverOf, euroAsset, marketView, signalOf, worldsOf } from './testing';

describe('Märkte der Übersicht', () => {
  const [bitcoin, og, alts, stocks, commodities] = worldsOf();

  it('fasst jeden Markt in einem Satz zusammen und sagt, wenn Daten fehlen', () => {
    expect(headline(bitcoin)).toBe('11 % unter dem Schnitt der letzten 200 Tage');
    expect(headline(og)).toBe('1 von 2 Coins über dem 200-Tage-Schnitt');
    expect(headline(alts)).toBe('Dazu fehlen gerade Daten.');
    expect(headline(stocks)).toBe('2 von 3 Märkten über dem 200-Tage-Schnitt');
    expect(headline(commodities)).toBe('Alle 2 unter dem langfristigen Schnitt');
  });

  it('nennt, was gerade fehlt', () => {
    expect(gaps(stocks)).toEqual(['Nasdaq 100']);
    // Dieselbe Lücke in zwei Bereichen steht nur einmal da.
    expect(gaps({ ...commodities, missing: ['Gold'], drivers: [driverOf({ missing: ['Dollar', 'Realzins'] }), driverOf({ missing: ['Dollar'] })] })).toEqual(['Gold', 'Dollar', 'Realzins']);
    expect(gaps(og)).toEqual([]);
  });

  it('vergleicht in Euro, die besten vorn; weitere Länder und einzelne Coins stehen nicht dabei', () => {
    expect(ranking(worldsOf(), 'month').map((r) => r.id)).toEqual(['gold', 'us', 'world', 'goods', 'og', 'bitcoin']);
    expect(ranking([{ ...bitcoin, index: assetOf({ id: 'bitcoin', month: 5, euro: { month: 2, quarter: null, year: 1 } }) }], 'month')[0].value).toBe(2);
    expect(ranking([{ ...commodities, index: null, assets: [euroAsset({ year: null })] }], 'year')).toEqual([]);
  });

  it('nennt den laufenden Kurs vor dem letzten Schlusskurs und erfindet keinen', () => {
    const [gold, copper] = commodities.assets;
    const live = { id: 'gold', price: 3369.12, unit: 'Unze', change24h: 0.4, regular: true, atUtc: '2026-12-28T12:00:00Z' };
    expect(currentPrice(gold, live)).toBe('3.369 € je Unze');
    expect(ounceNote(live.price, live.unit)).toBe('1 Unze = 31,1 g, also 108,32 € je Gramm');
    expect(ounceNote(80, 'Fass')).toBeNull();
    expect(currentPrice(gold, undefined)).toBeNull();
    expect(currentPrice(copper, undefined)).toBe('11.304 € je Tonne');
    expect(currentPrice(stocks.assets[0], { ...live, price: 7385.9, unit: 'Punkte' })).toBe('7.386 Punkte');
    expect(currentPrice(stocks.assets[1], { ...live, price: null, unit: null })).toBeNull();
    expect([standOf(gold), standOf(copper)]).toEqual(['Schlusskurs vom 26.12.2026', 'Mittel im Nov. 2026']);
  });

  it('setzt im Vergleich jede Linie vor einem Jahr auf 100', () => {
    const series = { days: [0, 365], values: [50, 60] };
    const view = marketView({ series: { 'og-index': series, 'btc-usd': { days: [0, 365], values: [10, 5] } } });
    const lines = chartOf(og, view).lines(view);
    expect(lines.map((l) => [l.name, l.values[0], l.values[365]])).toEqual([['Ältere Coins', 100, 120], ['Bitcoin', 100, 50]]);
  });

  it('zeigt Dominanz und Altcoin-Season bei den Altcoins', () => {
    const view = marketView({ signals: [signalOf(), signalOf({ id: 'season', area: 'altcoins' })] });
    expect(contextOf('alts', view).map((s) => s.id)).toEqual(['season']);
    expect(contextOf('og', view)).toEqual([]);
  });

  it('schreibt Vorzeichen aus', () => {
    expect([5.12, -3, 0, null].map(signedPercent)).toEqual(['+5,1 %', '−3,0 %', '0,0 %', null]);
  });
});
