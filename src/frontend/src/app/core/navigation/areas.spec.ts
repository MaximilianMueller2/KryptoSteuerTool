import { MENU_AREAS, NAV_AREAS, NavTab, areaOf, classOf, classTargets, currentTab, linkOf, nextTab, pagesOf, queryOf, tabTargets, titleOf } from './areas';

describe('Bereiche der Navigation', () => {
  const market = NAV_AREAS.find((a) => a.id === 'market')!;
  const current = (url: string) => { const a = areaOf(url); const t = a && currentTab(classOf(a, url) ?? a, url); return t && titleOf(t); };

  it('ordnet jede Seite genau einem Bereich und einem Reiter zu', () => {
    expect(current('/steuer')).toBe('Steuer-Übersicht');
    expect(current('/steuer/wertpapiere?jahr=2025')).toBe('Aktien und Fonds');
    expect(current('/konten')).toBe('Konten');
    expect(current('/meldung/neu?jahr=2025')).toBe('Krypto prüfen');
    expect(current('/steuererklaerung/profil/neu')).toBe('Steuererklärung');
    expect(current('/cockpit')).toBe('Vermögen');
    expect(current('/finanzplan?ansicht=ausgaben')).toBe('Ausgaben');
    expect(current('/finanzplan')).toBe('Finanzplan');
    expect(current('/markt?ansicht=meldungen')).toBe('Alle Märkte');
    expect(current('/markt/krypto/lage/og-coins')).toBe('Marktlage Krypto');
    expect(current('/markt/rohstoffe/lage')).toBe('Marktlage Rohstoffe');
    expect(current('/markt/krypto/indikatoren#zyklus')).toBe('Indikatoren Krypto');
    expect(current('/markt/krypto/coins/BTC')).toBe('Coin-Check');
  });

  it('beginnt mit den Konten als Grundlage, trennt eigene Daten vom Markt und lässt Start und Technisches draußen', () => {
    expect(NAV_AREAS.map((a) => `${a.group}:${a.id}`)).toEqual(['base:accounts', 'own:wealth', 'own:plan', 'own:tax', 'market:market']);
    expect(MENU_AREAS.map((a) => a.label)).toEqual(['Vermögen', 'Finanzplan', 'Steuer', 'Markt']);
    expect(areaOf('/')).toBeNull();
    expect(areaOf('/status')).toBeNull();
    expect(areaOf('/konten#hochladen')?.id).toBe('accounts');
  });

  it('nennt die Seiten eines Bereichs mit der Frage dazu, jede mit eigener Adresse', () => {
    const targets = (id: string, url: string) => tabTargets(NAV_AREAS.find((a) => a.id === id)!, url);
    expect(targets('tax', '/meldung/neu').map((t) => [t.link, t.current])).toEqual([['/steuer', false], ['/meldung/neu', true], ['/steuer/wertpapiere', false], ['/steuererklaerung', false]]);
    for (const a of NAV_AREAS) {
      const pages = pagesOf(a);
      expect(new Set(pages.map((t) => linkOf(t) + JSON.stringify(queryOf(t)))).size).toBe(pages.length);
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

  it('findet zu einer Ansicht oder einem Abschnitt die Seite, auf der er steht', () => {
    expect(current('/finanzplan?ansicht=regelmaessig')).toBe('Ausgaben');
    expect(current('/finanzplan?ansicht=bilanz')).toBe('Finanzplan');
    expect(current('/finanzplan?ansicht=reihenfolge')).toBe('Sparen und Ziele');
    expect(current('/finanzplan?ansicht=gibtesnicht')).toBe('Finanzplan');
    expect(current('/cockpit#geldfluss')).toBe('Verlauf');
    expect(current('/cockpit#bereich-Crypto')).toBe('Bestand');
    expect(current('/cockpit?ansicht=depot#orte')).toBe('Streuung');
    // Jeder Abschnitt gehört nur zu einer Seite.
    for (const a of NAV_AREAS) { const names = a.tabs.flatMap((t) => [t.view, ...(t.parts ?? [])]).filter(Boolean); expect(new Set(names).size, a.id).toBe(names.length); }
  });

  it('führt am Ende jeder eigenen Seite zur nächsten, von den Konten bis zur Steuererklärung', () => {
    const way: string[] = [];
    for (let t: NavTab | null = NAV_AREAS[0].tabs[0]; t; t = nextTab(t)) way.push(titleOf(t));
    expect(way).toEqual(['Konten', 'Vermögen', 'Bestand', 'Verlauf', 'Streuung', 'Finanzplan', 'Ausgaben', 'Sparen und Ziele', 'Rückblick', 'Steuer-Übersicht', 'Krypto prüfen', 'Aktien und Fonds', 'Steuererklärung']);
  });
});
