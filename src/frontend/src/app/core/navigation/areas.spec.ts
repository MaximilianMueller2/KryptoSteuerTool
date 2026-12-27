import { NAV_AREAS, areaOf, currentTab, targetsOf } from './areas';

describe('Bereiche der Navigation', () => {
  const current = (url: string) => { const a = areaOf(url); return a && currentTab(a, url)?.label; };

  it('ordnet jede Seite genau einem Bereich und einem Reiter zu', () => {
    expect(current('/steuer')).toBe('Steuer-Übersicht');
    expect(current('/konten')).toBe('Konten');
    expect(current('/meldung/neu?jahr=2025')).toBe('Krypto prüfen');
    expect(current('/steuererklaerung/profil/neu')).toBe('Steuererklärung');
    expect(current('/cockpit')).toBe('Vermögen');
    expect(current('/markt')).toBe('Marktlage');
    expect(current('/markt/rohstoffe')).toBe('Marktlage');
    expect(current('/markt/indikatoren#zyklus')).toBe('Bitcoin-Indikatoren');
    expect(current('/coins/BTC')).toBe('Coin-Check');
  });

  it('beginnt mit den Konten, trennt eigene Daten vom Markt und lässt Start und Technisches draußen', () => {
    expect(NAV_AREAS.map((a) => `${a.group}:${a.id}`)).toEqual(['own:accounts', 'own:tax', 'own:wealth', 'market:market', 'market:coins']);
    expect(areaOf('/')).toBeNull();
    expect(areaOf('/status')).toBeNull();
    expect(areaOf('/konten#hochladen')?.id).toBe('accounts');
  });

  it('nennt im Menü die Seiten eines Bereichs oder die Abschnitte seiner einzigen Seite, jeweils mit der Frage dazu', () => {
    const targets = (id: string, url: string) => targetsOf(NAV_AREAS.find((a) => a.id === id)!, url);
    expect(targets('tax', '/meldung/neu').map((t) => [t.link, t.current])).toEqual([['/steuer', false], ['/meldung/neu', true], ['/steuererklaerung', false]]);
    expect(targets('accounts', '/konten').map((t) => `${t.link}#${t.fragment}`)).toEqual(['/konten#hochladen', '/konten#konten', '/konten#bestand']);
    for (const a of NAV_AREAS) {
      expect(targets(a.id, '/').length).toBeGreaterThan(1);
      for (const t of targets(a.id, '/')) expect(t.about, t.label).toMatch(/\?$/);
    }
  });
});
