import { NAV_AREAS, areaOf, isCurrent } from './areas';

describe('Bereiche der Navigation', () => {
  const current = (url: string) => areaOf(url)?.tabs.filter((t) => isCurrent(t, url)).map((t) => t.label);

  it('ordnet jede Seite genau einem Bereich und einem Reiter zu', () => {
    expect(current('/')).toEqual(['Übersicht']);
    expect(current('/konten')).toEqual(['Konten']);
    expect(current('/meldung/neu?jahr=2025')).toEqual(['Krypto prüfen']);
    expect(current('/steuererklaerung/profil/neu')).toEqual(['Steuererklärung']);
    expect(current('/cockpit')).toEqual(['Cockpit']);
    expect(current('/markt')).toEqual(['Lage']);
    expect(current('/markt/indikatoren#zyklus')).toEqual(['Indikatoren']);
    expect(current('/markt/coins/BTC')).toEqual(['Coins']);
  });

  it('stellt die Steuer voran und lässt Technisches draußen', () => {
    expect(NAV_AREAS.map((a) => a.id)).toEqual(['tax', 'wealth', 'market']);
    expect(areaOf('/status')).toBeNull();
    expect(areaOf('/konten')?.id).toBe('wealth');
  });
});
