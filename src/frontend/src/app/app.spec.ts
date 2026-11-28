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

  it('zeigt Titel, Übersicht, Konten und den Einstieg in eine neue Steuermeldung – aber keine Formularschritte', async () => {
    const fixture = TestBed.createComponent(App);
    flushOverview(http);
    await fixture.whenStable();

    const bar = (fixture.nativeElement as HTMLElement).querySelector('mat-toolbar')!;
    expect(bar.textContent).toContain('Krypto-Steuer');
    expect(bar.querySelector('[data-testid="nav-home"]')?.textContent).toContain('Übersicht');
    expect(bar.querySelector('[data-testid="nav-accounts"]')?.textContent).toContain('Konten');
    expect(bar.querySelector('[data-testid="nav-new"]')?.getAttribute('href')).toBe('/meldung/neu');
    expect(bar.textContent).not.toContain('Euro-Kurse');
  });

  it('meldet eine nicht erreichbare API mit Hinweis', async () => {
    const fixture = TestBed.createComponent(App);
    http.expectOne('/api/overview').error(new ProgressEvent('error'));
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="offline"]')?.textContent).toContain('docker compose up -d postgres');
  });
});
