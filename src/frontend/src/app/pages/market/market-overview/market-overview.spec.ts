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

  it('sagt zuerst, was steigt und was fällt, und zeigt fünf Märkte', () => {
    const { fixture } = open();
    expect(text(fixture, 'balance')).toMatch(/Lage gut:.*Aktien.*Gemischt:.*Bitcoin.*Lage schlecht:.*OG-Coins, Rohstoffe/);
    const cards = [...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid^="card-"]')];
    expect(cards.map((c) => c.getAttribute('href'))).toEqual(['/markt/bitcoin', '/markt/og-coins', '/markt/altcoins', '/markt/aktien', '/markt/rohstoffe']);
    expect(text(fixture, 'card-og')).toContain('−7,2 %');
    expect(text(fixture, 'card-alts')).toContain('Dazu fehlen gerade Daten.');
  });

  it('vergleicht die Märkte über den gewählten Zeitraum', () => {
    const { fixture } = open();
    const names = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('ks-market-bars .name')].map((n) => n.textContent);
    el(fixture, 'period-month')!.click();
    fixture.detectChanges();
    expect(names()).toEqual(['Gold', 'Aktien weltweit', 'Rohstoffe gesamt', 'OG-Coins', 'Bitcoin']);
    expect(el(fixture, 'bar-gold')?.querySelector('.bar')?.classList).toContain('up');
    expect(el(fixture, 'bar-bitcoin')?.querySelector('.bar')?.classList).toContain('down');
  });

  it('zeigt die Meldungen in einer eigenen Ansicht', async () => {
    const { fixture } = open();
    await showView(fixture, 'meldungen');
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('ks-news-list a')?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(page.querySelector('ks-social-feed')).not.toBeNull();
    expect(page.querySelector('ks-world-card')).toBeNull();
  });

  it('zeigt ohne jede Kursreihe keine leeren Karten', () => {
    const { fixture } = open({ signals: [], worlds: worldsOf().map((w) => ({ ...w, score: null, index: null, assets: [] })) });
    expect((fixture.nativeElement as HTMLElement).querySelector('ks-world-card')).toBeNull();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('noch keine Marktdaten');
  });
});
