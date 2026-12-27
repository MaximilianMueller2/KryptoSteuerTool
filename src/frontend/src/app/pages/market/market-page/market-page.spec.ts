import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { showView } from '../../../testing';
import { AREAS } from '../market-readings';
import { marketView, signalOf } from '../testing';
import { MarketPage } from './market-page';

describe('MarketPage', () => {
  let fixture: ComponentFixture<MarketPage>;
  let http: HttpTestingController;
  const element = () => fixture.nativeElement as HTMLElement;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ imports: [MarketPage], providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MarketPage);
    fixture.detectChanges();
  });

  afterEach(() => vi.useRealTimers());

  it('zeigt die Lage, darunter den gewählten Bereich und die Schlagzeilen', async () => {
    http.expectOne('/api/market/refresh').flush(marketView());
    fixture.detectChanges();

    expect(element().querySelector('[data-testid="verdict"]')?.textContent).toBe('gemischt');
    expect(element().querySelector('.drivers')?.textContent?.replace(/\s+/g, ' ')).toMatch(/Hilft: MVRV.*Bremst: VIX/);
    expect(element().querySelector('[data-testid="area-valuation"]')?.textContent).toContain('eher bullish');
    expect(element().querySelector('[data-testid="area-economy"]')).toBeNull();
    const shown = () => [...element().querySelectorAll('.area h2')].map((h) => h.textContent?.replace(/\s+/g, ' ').trim());
    expect([...element().querySelectorAll('ks-view-tabs a')].map((a) => a.textContent)).toEqual(['Bewertung und Zyklus', 'Wirtschaft', 'Aktienmarkt', 'Meldungen']);
    expect(shown()).toEqual(['Bewertung und Zyklus eher bullish']);
    expect(element().querySelector('ks-news-list')).toBeNull();

    expect(element().querySelector('ks-market-chart')).toBeNull();
    element().querySelector<HTMLButtonElement>('[data-testid="charts-valuation"]')!.click();
    fixture.detectChanges();
    expect(element().querySelector('ks-market-chart h3')?.textContent).toBe('MVRV Ratio');

    await showView(fixture, 'economy');
    expect(shown()).toEqual(['Wirtschaft']);
    expect(element().querySelector('[data-testid="signal-debt"]')?.textContent).toContain('zur Einordnung');

    await showView(fixture, 'meldungen');
    expect(shown()).toEqual([]);
    expect(element().querySelector('ks-news-list a')?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(element().querySelector('ks-social-feed')).not.toBeNull();
  });

  it('holt den neuen Stand, solange im Hintergrund geladen wird, und stößt nicht jedes Mal neue Abrufe an', () => {
    http.expectOne('/api/market/refresh').flush(marketView({ signals: [], refreshing: true }));
    fixture.detectChanges();
    expect(element().querySelector('[role="status"]')?.textContent).toContain('Marktdaten werden geladen');
    expect(element().querySelector('[role="alert"]')).toBeNull();

    vi.advanceTimersByTime(4000);
    http.expectOne('/api/market').flush(marketView());
    fixture.detectChanges();
    expect(element().querySelector('[data-testid="market-summary"]')).not.toBeNull();
    vi.advanceTimersByTime(4000);
    http.expectNone('/api/market');
  });

  it('nennt gestörte Quellen, aber nicht den begrenzten Nachrichtendienst', async () => {
    const source = { website: 'https://x.example', checkedAtUtc: null, error: 'Nicht erreichbar' };
    http.expectOne('/api/market/refresh').flush(marketView({ news: [], sources: [{ id: 'btc-onchain', provider: 'Coin Metrics', ...source }, { id: 'news', provider: 'GDELT Project', ...source }] }));
    fixture.detectChanges();

    expect(element().querySelector('[data-testid="market-broken"]')?.textContent).toContain('Coin Metrics');
    expect(element().querySelector('[data-testid="market-broken"]')?.textContent).not.toContain('GDELT');
    await showView(fixture, 'meldungen');
    expect(element().querySelector('ks-news-list')?.textContent).toContain('begrenzt die Zahl der Abfragen');
  });

  it('hat in jedem Bereich ein eigenes Schaubild', async () => {
    http.expectOne('/api/market/refresh').flush(marketView({ signals: AREAS.map((a) => signalOf({ id: a.id, area: a.id })) }));
    fixture.detectChanges();
    for (const a of AREAS) {
      await showView(fixture, a.id);
      expect(element().querySelector(`#${a.id} .toggle`)?.textContent, a.id).toContain('anzeigen');
      if (a.id === 'mood') expect(element().querySelector('#mood a')?.getAttribute('href')).toBe('/markt/indikatoren?ansicht=stimmung');
    }
  });

  it('sagt dazu, wenn die Geschichte der üblichen Lesart widerspricht', () => {
    http.expectOne('/api/market/refresh').flush(marketView({ signals: [signalOf({ evidence: { days: 90, upShare: 0.4, usualShare: 0.6, episodes: 7, stable: true } })] }));
    fixture.detectChanges();
    expect(element().querySelector('.against')).not.toBeNull();
  });
});
