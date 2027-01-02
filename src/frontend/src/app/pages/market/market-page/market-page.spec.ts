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

  it('zeigt die Lage, darunter je Bereich eine Zeile zum Aufklappen', async () => {
    http.expectOne('/api/market/refresh').flush(marketView());
    fixture.detectChanges();

    expect(element().querySelector('[data-testid="verdict"]')?.textContent).toBe('gemischt');
    expect(element().querySelector('.drivers')?.textContent?.replace(/\s+/g, ' ')).toMatch(/Hilft: Bewertung.*Bremst: Nervosität/);
    expect(element().querySelector('[data-testid="area-valuation"]')?.textContent).toContain('eher positiv');
    expect(element().querySelector('[data-testid="area-economy"]')).toBeNull();
    const shown = () => [...element().querySelectorAll('.area')].map((h) => h.id);
    expect([...element().querySelectorAll('.part .name')].map((a) => a.textContent)).toEqual(['Bewertung und Zyklus', 'Wirtschaft', 'Aktienmarkt']);
    expect(shown()).toEqual([]);
    element().querySelector<HTMLButtonElement>('[data-testid="part-valuation"]')!.click();
    fixture.detectChanges();
    expect(shown()).toEqual(['valuation']);

    expect(element().querySelector('ks-market-chart')).toBeNull();
    element().querySelector<HTMLButtonElement>('[data-testid="charts-valuation"]')!.click();
    fixture.detectChanges();
    expect(element().querySelector('ks-market-chart h3')?.textContent).toBe('MVRV Ratio');

    await showView(fixture, 'economy');
    expect(shown()).toEqual(['valuation', 'economy']);
    expect(element().querySelector('[data-testid="signal-debt"]')?.textContent).toContain('zur Einordnung');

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

  it('nennt gestörte Quellen, aber nicht den begrenzten Nachrichtendienst', () => {
    const source = { website: 'https://x.example', checkedAtUtc: null, error: 'Nicht erreichbar', outdated: true };
    http.expectOne('/api/market/refresh').flush(marketView({ news: [], sources: [{ id: 'btc-onchain', provider: 'Coin Metrics', ...source }, { id: 'news', provider: 'GDELT Project', ...source }] }));
    fixture.detectChanges();

    expect(element().querySelector('[data-testid="broken-sources"]')?.textContent).toContain('Coin Metrics');
    expect(element().querySelector('[data-testid="broken-sources"]')?.textContent).not.toContain('GDELT');
  });

  it('fragt auf Knopfdruck sofort neu und zeigt, dass und mit welchem Ergebnis geprüft wird', () => {
    const source = { id: 'btc-onchain', provider: 'Coin Metrics', website: 'https://x.example', checkedAtUtc: '2027-01-01T12:00:00Z', nextAtUtc: '2027-01-01T12:05:00Z', error: 'Antwortet zu langsam', outdated: true };
    http.expectOne('/api/market/refresh').flush(marketView({ sources: [source] }));
    fixture.detectChanges();
    const note = () => element().querySelector('[data-testid="broken-sources"]');
    const again = () => element().querySelector<HTMLButtonElement>('[data-testid="sources-again"]')!;
    expect(note()?.textContent).toContain('Antwortet zu langsam');
    again().click();

    http.expectOne('/api/market/refresh?again=true').flush(marketView({ sources: [{ ...source, checking: true }] }));
    fixture.detectChanges();
    expect(again().disabled).toBe(true);
    expect(again().textContent).toContain('Wird geprüft');
    expect(element().querySelector('mat-progress-bar'), 'der Rest der Seite ist aktuell').toBeNull();

    vi.advanceTimersByTime(4000);
    http.expectOne('/api/market').flush(marketView({ sources: [source] }));
    fixture.detectChanges();
    expect(element().querySelector('[data-testid="sources-result"]')?.textContent).toContain('weiterhin keine Antwort');

    again().click();
    http.expectOne('/api/market/refresh?again=true').flush(marketView({ sources: [{ ...source, error: null, outdated: false }] }));
    fixture.detectChanges();
    expect(note()).toBeNull();
  });

  it('hat in jedem Bereich ein eigenes Schaubild', async () => {
    http.expectOne('/api/market/refresh').flush(marketView({ signals: AREAS.map((a) => signalOf({ id: a.id, area: a.id })) }));
    fixture.detectChanges();
    for (const a of AREAS) {
      await showView(fixture, a.id);
      expect(element().querySelector(`#${a.id} .toggle`)?.textContent, a.id).toContain('anzeigen');
      if (a.id === 'mood') expect(element().querySelector('#mood a')?.getAttribute('href')).toBe('/markt/krypto/indikatoren?ansicht=stimmung');
    }
  });

  it('sagt dazu, wenn die Geschichte der üblichen Lesart widerspricht', () => {
    http.expectOne('/api/market/refresh').flush(marketView({ signals: [signalOf({ evidence: { days: 90, upShare: 0.4, usualShare: 0.6, episodes: 7, stable: true } })] }));
    fixture.detectChanges();
    element().querySelector<HTMLButtonElement>('.part button')!.click();
    fixture.detectChanges();
    expect(element().querySelector('.against')).not.toBeNull();
  });
});
