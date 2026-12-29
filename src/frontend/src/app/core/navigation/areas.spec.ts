import { NAV_AREAS, areaOf, classOf, classTargets, currentTab, pagesOf, tabTargets, titleOf } from './areas';

describe('Bereiche der Navigation', () => {
  const market = NAV_AREAS.find((a) => a.id === 'market')!;
  const current = (url: string) => { const a = areaOf(url); const t = a && currentTab(classOf(a, url) ?? a, url); return t && titleOf(t); };

  it('ordnet jede Seite genau einem Bereich und einem Reiter zu', () => {
    expect(current('/steuer')).toBe('Steuer-Übersicht');
    expect(current('/konten')).toBe('Konten');
    expect(current('/meldung/neu?jahr=2025')).toBe('Krypto prüfen');
    expect(current('/steuererklaerung/profil/neu')).toBe('Steuererklärung');
    expect(current('/cockpit')).toBe('Vermögen');
    expect(current('/finanzplan?ansicht=ausgaben')).toBe('Finanzplan');
    expect(current('/markt?ansicht=meldungen')).toBe('Alle Märkte');
    expect(current('/markt/krypto/lage/og-coins')).toBe('Marktlage Krypto');
    expect(current('/markt/rohstoffe/lage')).toBe('Marktlage Rohstoffe');
    expect(current('/markt/krypto/indikatoren#zyklus')).toBe('Indikatoren Krypto');
    expect(current('/markt/krypto/coins/BTC')).toBe('Coin-Check');
  });

  it('beginnt mit den Konten, trennt eigene Daten vom Markt und lässt Start und Technisches draußen', () => {
    expect(NAV_AREAS.map((a) => `${a.group}:${a.id}`)).toEqual(['own:accounts', 'own:tax', 'own:wealth', 'own:plan', 'market:market']);
    expect(areaOf('/')).toBeNull();
    expect(areaOf('/status')).toBeNull();
    expect(areaOf('/konten#hochladen')?.id).toBe('accounts');
  });

  it('nennt die Seiten eines Bereichs mit der Frage dazu, jede mit eigener Adresse', () => {
    const targets = (id: string, url: string) => tabTargets(NAV_AREAS.find((a) => a.id === id)!, url);
    expect(targets('tax', '/meldung/neu').map((t) => [t.link, t.current])).toEqual([['/steuer', false], ['/meldung/neu', true], ['/steuererklaerung', false]]);
    for (const a of NAV_AREAS) {
      const pages = pagesOf(a);
      expect(new Set(pages.map((t) => t.path)).size).toBe(pages.length);
      for (const t of pages) expect(t.about, t.label).toMatch(/\?$/);
    }
    const names = NAV_AREAS.flatMap(pagesOf).map(titleOf);
    expect(new Set(names).size).toBe(names.length);
  });

  it('trennt Krypto, Aktien und Rohstoffe; beim Wechsel bleibt die Seite, wenn es sie dort gibt', () => {
    const links = (url: string) => classTargets(market, url).map((c) => [c.link, c.current]);
    expect(links('/markt')).toEqual([['/markt/krypto/lage', false], ['/markt/aktien/lage', false], ['/markt/rohstoffe/lage', false]]);
    expect(links('/markt/aktien/lage?wert=japan')).toEqual([['/markt/krypto/lage', false], ['/markt/aktien/lage', true], ['/markt/rohstoffe/lage', false]]);
    expect(links('/markt/krypto/prognose')).toEqual([['/markt/krypto/prognose', true], ['/markt/aktien/prognose', false], ['/markt/rohstoffe/prognose', false]]);
    expect(links('/markt/krypto/indikatoren')).toEqual([['/markt/krypto/indikatoren', true], ['/markt/aktien/indikatoren', false], ['/markt/rohstoffe/indikatoren', false]]);
    expect(classTargets(areaOf('/steuer')!, '/steuer')).toEqual([]);
  });
});
