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

  it('zeigt Titel und die vier nummerierten Schritte', async () => {
    const fixture = TestBed.createComponent(App);
    flushOverview(http);
    await fixture.whenStable();

    const bar = (fixture.nativeElement as HTMLElement).querySelector('mat-toolbar')!;
    expect(bar.textContent).toContain('Krypto-Steuer');
    expect([...bar.querySelectorAll('nav .step b')].map((b) => b.textContent?.trim())).toEqual(['1', '2', '3', '4']);
  });

  it('zeigt die Zahl offener Punkte an „Prüfen“', async () => {
    const fixture = TestBed.createComponent(App);
    flushOverview(http, { openFindings: 14 });
    await fixture.whenStable();

    const count = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="nav-review-count"]')!;
    expect(count.textContent?.trim()).toBe('14');
  });

  it('meldet eine nicht erreichbare API mit Hinweis', async () => {
    const fixture = TestBed.createComponent(App);
    http.expectOne('/api/overview').error(new ProgressEvent('error'));
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="offline"]')?.textContent).toContain('docker compose up -d postgres');
  });
});
