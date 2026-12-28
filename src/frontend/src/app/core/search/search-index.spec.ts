import { NAV_AREAS } from '../navigation/areas';
import { ENTRIES, find } from './search-index';

describe('Suche', () => {
  const titles = (q: string) => find(ENTRIES, q).map((e) => e.title);

  it('findet Seiten unter ihrem Namen und unter dem, was man eigentlich sucht', () => {
    expect(titles('kursp')[0]).toBe('Kursprognose');
    expect(titles('gold')[0]).toBe('Marktlage Rohstoffe');
    expect(titles('DAX')).toEqual(['Marktlage Aktien']);
    expect(titles('haltefrist')[0]).toBe('Bestand heute');
    expect(titles('fear greed')).toEqual(['Sentiment & Fed']);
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
    for (const t of NAV_AREAS.flatMap((a) => a.tabs)) expect(ENTRIES.some((e) => e.title === t.label), t.label).toBe(true);
  });
});
