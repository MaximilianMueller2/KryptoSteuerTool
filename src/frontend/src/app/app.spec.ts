import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { App } from './app';
import { flushOverview } from './testing';

describe('App', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  it('zeigt Start, Konten und Steuererklärung in der Reihenfolge des Ablaufs', async () => {
    const fixture = TestBed.createComponent(App);
    flushOverview(http);
    await fixture.whenStable();

    const bar = (fixture.nativeElement as HTMLElement).querySelector('mat-toolbar')!;
    expect(bar.textContent).toContain('Krypto-Steuer');
    expect([...bar.querySelectorAll('nav a')].map((a) => a.getAttribute('href'))).toEqual(['/', '/cockpit', '/konten', '/steuererklaerung', '/markt', '/bitcoin']);
    // Technisches steht in der Fußzeile, nicht neben den Aufgaben.
    expect((fixture.nativeElement as HTMLElement).querySelector('footer [data-testid="nav-status"]')?.getAttribute('href')).toBe('/status');
  });

  it('meldet eine nicht erreichbare API mit Hinweis', async () => {
    const fixture = TestBed.createComponent(App);
    http.expectOne('/api/overview').error(new ProgressEvent('error'));
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="offline"]')?.textContent).toContain('docker compose up -d postgres');
  });

  it('ruft beim Öffnen alle angebundenen Konten ab und zeigt das nur, solange es läuft', async () => {
    vi.useFakeTimers();
    try {
      const fixture = TestBed.createComponent(App);
      flushOverview(http);
      http.expectOne((r) => r.method === 'POST' && r.url === '/api/connections/refresh').flush({ running: true, accounts: [] });
      fixture.detectChanges();
      const pill = () => (fixture.nativeElement as HTMLElement).querySelector('[data-testid="refreshing"]');
      expect(pill()?.textContent).toContain('Konten werden aktualisiert');

      vi.advanceTimersByTime(2000);
      http.expectOne('/api/connections').flush({ running: false, accounts: [] });
      fixture.detectChanges();
      expect(pill()).toBeNull();
      // Neue Buchungen ändern die Übersicht.
      http.expectOne('/api/overview');
    } finally {
      vi.useRealTimers();
    }
  });
});
