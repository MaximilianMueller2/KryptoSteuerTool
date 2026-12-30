import { ageOf, match, percentText, priceText, supplyReading } from './coin-readings';
import { cards, facts } from './testing';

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
});
