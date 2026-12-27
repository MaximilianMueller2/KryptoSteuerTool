import { balance, chartOf, contextOf, headline, ranking, signedPercent } from './worlds';
import { assetOf, marketView, signalOf, worldsOf } from './testing';

describe('Märkte der Übersicht', () => {
  const [bitcoin, og, alts, stocks, commodities] = worldsOf();

  it('fasst jeden Markt in einem Satz zusammen und sagt, wenn Daten fehlen', () => {
    expect(headline(bitcoin)).toBe('11 % unter dem Schnitt der letzten 200 Tage');
    expect(headline(og)).toBe('1 von 2 Coins über dem 200-Tage-Schnitt');
    expect(headline(alts)).toBe('Dazu fehlen gerade Daten.');
    expect(headline(stocks)).toBe('Über dem 200-Tage-Schnitt');
    expect(headline(commodities)).toBe('Alle 2 unter dem 200-Tage-Schnitt');
  });

  it('teilt die Märkte nach ihrer Lage auf und lässt unbekannte weg', () => {
    expect(balance(worldsOf())).toEqual({ up: ['Aktien'], mixed: ['Bitcoin'], down: ['OG-Coins', 'Rohstoffe'] });
  });

  it('stellt die besten nach vorn; einzelne Coins stehen nicht dabei', () => {
    expect(ranking(worldsOf(), 'month').map((r) => r.id)).toEqual(['gold', 'world', 'goods', 'og', 'bitcoin']);
    expect(ranking([{ ...commodities, assets: [assetOf({ year: null })] }], 'year')).toEqual([]);
  });

  it('setzt im Vergleich jede Linie vor einem Jahr auf 100', () => {
    const series = { days: [0, 365], values: [50, 60] };
    const view = marketView({ series: { 'og-index': series, 'btc-usd': { days: [0, 365], values: [10, 5] } } });
    const lines = chartOf(og, view).lines(view);
    expect(lines.map((l) => [l.name, l.values[0], l.values[365]])).toEqual([['OG-Coins', 100, 120], ['Bitcoin', 100, 50]]);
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
