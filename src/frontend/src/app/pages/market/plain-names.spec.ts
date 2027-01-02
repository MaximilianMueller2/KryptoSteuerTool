import { knownName, plainName } from './plain-names';

describe('Einfache Namen der Kennzahlen', () => {
  it('sagt, was gemessen wird, und behält den üblichen Namen daneben', () => {
    const mvrv = { id: 'mvrv', name: 'MVRV Ratio' };
    expect([plainName(mvrv), knownName(mvrv)]).toEqual(['Bewertung', 'MVRV Ratio']);
  });

  it('lässt die Quelle beim Fear & Greed Index stehen', () => {
    expect(knownName({ id: 'fear', name: 'Fear & Greed Index (alternative.me)' })).toContain('alternative.me');
  });

  it('nennt Unbekanntes und schon Deutsches nur einmal', () => {
    expect([plainName({ id: 'neu', name: 'Neue Zahl' }), knownName({ id: 'neu', name: 'Neue Zahl' })]).toEqual(['Neue Zahl', null]);
  });
});
