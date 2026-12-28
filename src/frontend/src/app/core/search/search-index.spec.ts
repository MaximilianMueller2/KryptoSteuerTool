import { NAV_AREAS, pagesOf, titleOf } from '../navigation/areas';
import { ENTRIES, find } from './search-index';

describe('Suche', () => {
  const titles = (q: string) => find(ENTRIES, q).map((e) => e.title);

  it('findet Seiten unter ihrem Namen und unter dem, was man eigentlich sucht', () => {
    expect(titles('kursp')[0]).toBe('Kursprognose Krypto');
    expect(titles('kakao')).toEqual(['Marktlage Rohstoffe']);
    expect(titles('marktlage').slice(0, 3)).toEqual(['Marktlage Krypto', 'Marktlage Aktien', 'Marktlage Rohstoffe']);
    expect(titles('gold')[0]).toBe('Marktlage Rohstoffe');
    expect(titles('DAX')).toEqual(['Marktlage Aktien', 'Indikatoren Aktien', 'Kursprognose Aktien']);
    expect(titles('macd')[0]).toBe('RSI, MACD und Bollinger Bands');
    expect(titles('indikatoren').slice(0, 3)).toEqual(['Indikatoren Krypto', 'Indikatoren Aktien', 'Indikatoren Rohstoffe']);
    expect(titles('haltefrist')[0]).toBe('Bestand heute');
    expect(titles('fear greed').slice(0, 2)).toEqual(['Sentiment & Fed', 'Sentiment Aktien']);
    expect(titles('cockpit')[0]).toBe('Vermögen');
    expect(titles('mica')).toEqual(['Passende Börse finden']);
    expect(titles('elster')[0]).toBe('Steuererklärung');
  });

  it('versteht Umlaute auch ohne Punkte und findet nichts Falsches', () => {
    expect(titles('vermogen')[0]).toBe('Vermögen');
    expect(titles('')).toEqual([]);
    expect(titles('xyzabc')).toEqual([]);
    expect(titles('gold xyzabc')).toEqual([]);
  });

  it('kennt jede Seite des Menüs', () => {
    for (const t of NAV_AREAS.flatMap(pagesOf)) expect(ENTRIES.some((e) => e.title === titleOf(t)), titleOf(t)).toBe(true);
  });
});
