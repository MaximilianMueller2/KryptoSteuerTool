import { ageOf, holdings, match, percentText, priceText, supplyReading } from './coin-readings';
import { card, cards, facts } from './testing';
import { WealthView } from '../../core/api/wealth-api';

const clean = (t: string | null) => t?.replace(/\s+/g, ' ');

describe('Lesart der Coin-Steckbriefe', () => {
  it('trennt Urgesteine von Newcomern', () => {
    expect([2009, 2017, 2018, 2022, 2023, 2025].map(ageOf)).toEqual(['old', 'old', null, null, 'new', 'new']);
  });

  it('misst nur, was wichtig ist, und zählt Unbekanntes wie schwach', () => {
    const [neu, btc] = cards;
    expect(match(btc, ['Speed'])).toBe(1);
    expect(match(btc, ['Speed', 'Security'])).toBe(3);
    expect(match(neu, ['Quantum'])).toBe(1);
    expect(match(btc, [])).toBeNull();
  });

  it('erklärt die Menge ohne falsche Obergrenze', () => {
    expect(supplyReading(facts())?.share).toBe(20 / 21);
    expect(clean(supplyReading(facts())!.text)).toBe('Mehr als 21 Mio. wird es nie geben.');
    expect(supplyReading(facts({ maxSupply: null }))).toEqual({ share: null, text: 'Keine feste Obergrenze.' });
    expect(supplyReading(facts({ maxSupply: null, circulating: 60, totalSupply: 80 }))?.share).toBe(0.75);
    expect(supplyReading(facts({ circulating: null }))).toBeNull();
  });

  it('zeigt auch winzige Kurse und Veränderungen mit Vorzeichen', () => {
    expect(clean(priceText(46_405))).toBe('46.405 €');
    expect(clean(priceText(0.00008123))).toBe('0,0000812 €');
    expect(clean(percentText(-43.21))).toBe('−43 %');
    expect(clean(percentText(0.74))).toBe('+0,7 %');
  });

  it('erkennt den eigenen Bestand, auch über ein früheres Kürzel und Fonds auf einen Coin', () => {
    const position = (symbol: string | null, coin: string | null, valueEur: number | null, quantity = 1) => ({ symbol, coin, valueEur, quantity, name: symbol ?? '' });
    const view = {
      groups: [
        { class: 'Crypto', positions: [position('FTM', 'FTM', 10), position('BTC', 'BTC', 5), position('LEER', 'LEER', 0, 0), position('XYZ', null, null)] },
        { class: 'Securities', positions: [position('ETF', 'BTC', 7), position('AKTIE', null, 99)] },
      ],
    } as unknown as WealthView;
    expect([...holdings(view, cards)]).toEqual([['S', 10], ['BTC', 12], ['XYZ', null]]);
    expect(holdings(view, [card('BTC', [])]).has('FTM')).toBe(true);
  });
});
