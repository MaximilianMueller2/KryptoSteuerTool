import { el, setup, showView, text } from '../../../testing';
import { marketView, worldsOf } from '../testing';
import { MarketOverview } from './market-overview';

describe('Marktlage über alle Märkte', () => {
  function open(change: Parameters<typeof marketView>[0] = {}) {
    const { http, create } = setup(MarketOverview);
    const fixture = create();
    http.expectOne('/api/market/refresh').flush(marketView(change));
    fixture.detectChanges();
    return { http, fixture };
  }

  it('zeigt Krypto, Aktien und Rohstoffe mit ihrer Lage und ihren Seiten', () => {
    const { fixture } = open();
    const links = (id: string) => [...el(fixture, id)!.querySelectorAll('nav a')].map((a) => a.getAttribute('href'));
    expect(text(fixture, 'class-card-crypto')).toMatch(/Krypto.*eher negativ.*Bitcoin.*−16,7 %.*Ältere Coins.*−7,2 %/);
    expect(links('class-card-crypto')).toEqual(['/markt/krypto/lage', '/markt/krypto/indikatoren', '/markt/krypto/prognose', '/markt/krypto/coins']);
    expect(text(fixture, 'class-card-stocks')).toMatch(/positiv.*Aktien weltweit.*\+2,7 %.*Vorn: ?USA.*\+3,0 %.*Hinten: ?China.*−4,0 %/);
    expect(links('class-card-stocks')).toEqual(['/markt/aktien/lage', '/markt/aktien/indikatoren', '/markt/aktien/prognose', '/markt/aktien/check']);
    expect(el(fixture, 'class-card-stocks')!.querySelector('li a')?.getAttribute('href')).toBe('/markt/aktien/lage?wert=us&ansicht=genau');
  });

  it('nennt Coins hier in Euro, wie im Vergleich darunter', () => {
    const { fixture } = open({ worlds: worldsOf().map((w) => (w.id === 'bitcoin' ? { ...w, index: { ...w.index!, euro: { month: -15.5, quarter: -9, year: 1 } } } : w)) });
    expect(text(fixture, 'class-card-crypto')).toMatch(/−15,5 %.*in Euro/);
  });

  it('sagt, wenn zu einer Klasse Daten fehlen', () => {
    const { fixture } = open({ worlds: worldsOf().map((w) => (w.id === 'stocks' ? { ...w, score: null, index: null, assets: [] } : w)) });
    expect(text(fixture, 'class-card-stocks')).toContain('Dazu fehlen gerade Daten.');
    expect(text(fixture, 'class-card-commodities')).toContain('Rohstoffe gesamt');
  });

  it('sagt „wird geladen“, solange die Daten noch unterwegs sind', () => {
    const { fixture } = open({ refreshing: true, worlds: worldsOf().map((w) => (w.id === 'stocks' ? { ...w, score: null, index: null, assets: [] } : w)) });
    expect(text(fixture, 'class-card-stocks')).toContain('Wird geladen');
  });

  it('vergleicht die Märkte über den gewählten Zeitraum', () => {
    const { fixture } = open();
    const names = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('ks-market-bars .name')].map((n) => n.textContent);
    el(fixture, 'period-month')!.click();
    fixture.detectChanges();
    expect(names()).toEqual(['Gold', 'USA', 'Aktien weltweit', 'Rohstoffe gesamt', 'Ältere Coins', 'Bitcoin']);
    expect(el(fixture, 'bar-gold')?.querySelector('.bar')?.classList).toContain('up');
    expect(el(fixture, 'bar-bitcoin')?.querySelector('.bar')?.classList).toContain('down');
  });

  it('zeigt die Meldungen in einer eigenen Ansicht', async () => {
    const { fixture } = open();
    await showView(fixture, 'meldungen');
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('ks-news-list a')?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(page.querySelector('ks-social-feed')).not.toBeNull();
    expect(page.querySelector('ks-class-card')).toBeNull();
  });

  it('zeigt ohne jede Kursreihe keine leeren Karten', () => {
    const { fixture } = open({ signals: [], worlds: worldsOf().map((w) => ({ ...w, score: null, index: null, assets: [] })) });
    expect((fixture.nativeElement as HTMLElement).querySelector('ks-class-card')).toBeNull();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('noch keine Marktdaten');
  });
});
