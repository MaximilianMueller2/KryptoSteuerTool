import { NAV_AREAS, areaOf, currentTab, tabTargets } from './areas';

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

  it('nennt die Seiten eines Bereichs mit der Frage dazu, jede mit eigener Adresse', () => {
    const targets = (id: string, url: string) => tabTargets(NAV_AREAS.find((a) => a.id === id)!, url);
    expect(targets('tax', '/meldung/neu').map((t) => [t.link, t.current])).toEqual([['/steuer', false], ['/meldung/neu', true], ['/steuererklaerung', false]]);
    for (const a of NAV_AREAS) {
      expect(new Set(targets(a.id, '/').map((t) => t.link)).size).toBe(a.tabs.length);
      for (const t of targets(a.id, '/')) expect(t.about, t.label).toMatch(/\?$/);
    }
  });
});
