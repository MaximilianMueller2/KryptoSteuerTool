import { TestBed } from '@angular/core/testing';
import { Event, NavigationEnd, NavigationStart, Router, provideRouter } from '@angular/router';
import { Location } from '@angular/common';
import { Subject } from 'rxjs';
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

  it('zeigt fünf Bereiche und darunter die Schritte zur Steuererklärung in ihrer Reihenfolge', async () => {
    const router = TestBed.inject(Router);
    router.resetConfig([{ path: '**', children: [] }]);
    const fixture = TestBed.createComponent(App);
    flushOverview(http);
    await fixture.whenStable();
    // Die Startseite gehört zu keinem Bereich.
    expect((fixture.nativeElement as HTMLElement).querySelector('.sub')).toBeNull();
    const home = () => (fixture.nativeElement as HTMLElement).querySelector('[data-testid="home"]')!.getAttribute('aria-current');
    expect(home()).toBe('page');
    await router.navigateByUrl('/steuer');
    fixture.detectChanges();

    expect(home()).toBeNull();
    const bar = (fixture.nativeElement as HTMLElement).querySelector('mat-toolbar')!;
    expect(bar.textContent).toContain('Benouly');
    expect(bar.textContent).toContain('Total Financial Control');
    expect((fixture.nativeElement as HTMLElement).querySelector('footer')!.textContent).toContain('Benouly Financial Assistant');
    expect([...bar.querySelectorAll('nav a')].map((a) => a.getAttribute('href'))).toEqual(['/', '/konten', '/steuer', '/cockpit', '/finanzplan', '/markt']);
    const tabs = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.tabs a')];
    expect(tabs.map((a) => a.getAttribute('href'))).toEqual(['/steuer', '/meldung/neu', '/steuererklaerung']);
    expect(tabs.find((a) => a.getAttribute('aria-current') === 'page')?.textContent).toBe('Steuer-Übersicht');
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="purpose"]')?.textContent).toContain('Steuererklärung');
    // Technisches steht in der Fußzeile, nicht neben den Aufgaben.
    expect((fixture.nativeElement as HTMLElement).querySelector('footer')!.textContent).toContain('keine Steuer- oder Anlageberatung');
    expect((fixture.nativeElement as HTMLElement).querySelector('footer [data-testid="nav-about"]')?.getAttribute('href')).toBe('/ueber');
    expect((fixture.nativeElement as HTMLElement).querySelector('footer [data-testid="nav-status"]')?.getAttribute('href')).toBe('/status');
  });

  it('zeigt die zweite Leiste schon, bevor die Seite geladen ist', () => {
    TestBed.inject(Location).go('/markt/aktien/lage?ansicht=genau');
    const fixture = TestBed.createComponent(App);
    flushOverview(http);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('.switch [aria-current]')?.getAttribute('href')).toBe('/markt/aktien/lage');
  });

  it('schaltet im Markt zwischen Krypto, Aktien und Rohstoffen um und zeigt die Seiten der gewählten Klasse', async () => {
    const router = TestBed.inject(Router);
    router.resetConfig([{ path: '**', children: [] }]);
    const fixture = TestBed.createComponent(App);
    flushOverview(http);
    const links = (css: string) => [...(fixture.nativeElement as HTMLElement).querySelectorAll(css)].map((a) => a.getAttribute('href'));
    await router.navigateByUrl('/markt');
    fixture.detectChanges();
    expect(links('.switch a')).toEqual(['/markt/krypto/lage', '/markt/aktien/lage', '/markt/rohstoffe/lage']);
    expect(links('.switch [aria-current]')).toEqual([]);
    expect(links('.tabs a')).toEqual(['/markt', '/markt/wissen']);

    await router.navigateByUrl('/markt/krypto/indikatoren');
    fixture.detectChanges();
    expect(links('.switch [aria-current]')).toEqual(['/markt/krypto/indikatoren']);
    expect(links('.tabs a')).toEqual(['/markt/krypto/lage', '/markt/krypto/indikatoren', '/markt/krypto/prognose', '/markt/krypto/coins']);
    await router.navigateByUrl('/markt/aktien/lage');
    fixture.detectChanges();
    expect(links('.tabs a')).toEqual(['/markt/aktien/lage', '/markt/aktien/indikatoren', '/markt/aktien/prognose', '/markt/aktien/check']);
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="purpose"]')?.textContent).toContain('42 Aktienmärkte');
  });

  it('beginnt eine andere Seite oben und lässt beim Wechsel der Ansicht die Stelle stehen', async () => {
    const router = TestBed.inject(Router);
    router.resetConfig([{ path: '**', children: [] }]);
    const scroll = vi.spyOn(window, 'scrollTo').mockImplementation(() => undefined);
    try {
      TestBed.createComponent(App);
      await router.navigateByUrl('/markt');
      expect(scroll).toHaveBeenCalledWith(0, 0);
      scroll.mockClear();
      await router.navigateByUrl('/markt?ansicht=money');
      await router.navigateByUrl('/konten#hochladen');
      expect(scroll).not.toHaveBeenCalled();
    } finally {
      scroll.mockRestore();
    }
  });

  it('springt zu einem Abschnitt, auch bei einem zweiten Tipp, aber nicht beim Zurückgehen', async () => {
    const router = TestBed.inject(Router);
    router.resetConfig([{ path: '**', children: [] }]);
    const target = document.body.appendChild(document.createElement('div'));
    target.id = 'bestand';
    const jump = (target.scrollIntoView = vi.fn());
    try {
      TestBed.createComponent(App);
      await router.navigateByUrl('/cockpit#bestand');
      expect(jump).toHaveBeenCalledTimes(1);
      await router.navigateByUrl('/cockpit#bestand');
      expect(jump).toHaveBeenCalledTimes(2);
      await router.navigateByUrl('/konten');
      (router.events as Subject<Event>).next(new NavigationStart(9, '/cockpit#bestand', 'popstate'));
      (router.events as Subject<Event>).next(new NavigationEnd(9, '/cockpit#bestand', '/cockpit#bestand'));
      expect(jump).toHaveBeenCalledTimes(2);
    } finally {
      target.remove();
    }
  });

  it('zeigt oben, dass die angebundenen Konten live sind, und prüft sie laufend', async () => {
    vi.useFakeTimers();
    try {
      const fixture = TestBed.createComponent(App);
      flushOverview(http);
      const account = { accountId: 'b1', account: 'Bitget', provider: 'bitget', bookings: true, live: true, providerName: 'Bitget', running: false, lastSyncAtUtc: '', error: null, newTransactions: 0, balanceAtUtc: '2026-12-27T20:00:00Z' };
      http.expectOne('/api/connections/refresh').flush({ running: false, accounts: [account] });
      fixture.detectChanges();
      const live = () => (fixture.nativeElement as HTMLElement).querySelector('[data-testid="live-accounts"]');
      expect(live()?.textContent).toContain('1 Konto live');
      expect(live()?.getAttribute('href')).toBe('/konten');

      // Eine Wallet bringt nur ab und zu ihren Stand.
      const wallet = { ...account, accountId: 'w1', provider: 'wallet', bookings: false, live: false };
      const next = (accounts: object[]) => {
        vi.advanceTimersByTime(10_000);
        http.expectOne('/api/connections/watch').flush({ running: false, accounts });
        fixture.detectChanges();
      };
      next([account, wallet]);
      expect(live()?.textContent).toContain('1 Konto live');
      next([wallet]);
      expect(live()?.textContent).toContain('1 Konto verbunden');
      expect(live()?.querySelector('mat-icon')).toBeNull();

      vi.advanceTimersByTime(10_000);
      http.expectOne('/api/connections/watch').flush({ running: false, accounts: [{ ...account, error: 'Key abgelaufen' }] });
      fixture.detectChanges();
      expect(live()?.textContent).toContain('Abruf gestört');
      // Neben dem Menü steht nur das Zeichen: Eine Störung darf nicht allein an der Farbe hängen.
      expect(live()?.querySelector('mat-icon')?.textContent).toBe('sync_problem');
      expect(live()?.getAttribute('title')).toBe('Abruf gestört');
    } finally {
      vi.useRealTimers();
    }
  });

  it('richtet mitlaufende Leisten nach der wirklichen Höhe der Kopfzeile aus', async () => {
    let grown: () => void = vi.fn();
    const disconnect = vi.fn();
    vi.stubGlobal('ResizeObserver', class { constructor(f: () => void) { grown = f; } observe = vi.fn(); disconnect = disconnect; });
    const root = document.documentElement.style;
    try {
      const fixture = TestBed.createComponent(App);
      flushOverview(http);
      await fixture.whenStable();
      const bar = (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.bar')!;
      vi.spyOn(bar, 'offsetHeight', 'get').mockReturnValue(114);
      bar.style.top = '-52px';
      grown();
      expect(root.getPropertyValue('--ks-bar')).toBe('62px');
      fixture.destroy();
      expect(disconnect).toHaveBeenCalled();
      expect(root.getPropertyValue('--ks-bar')).toBe('');
    } finally {
      root.removeProperty('--ks-bar');
      vi.unstubAllGlobals();
    }
  });

  it('meldet eine nicht erreichbare API mit Hinweis', async () => {
    const fixture = TestBed.createComponent(App);
    http.expectOne('/api/overview').error(new ProgressEvent('error'));
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="offline"]')?.textContent).toContain('docker compose up -d postgres');

    const close = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[data-testid="offline"] [data-testid="alert-close"]');
    close!.click();
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="offline"]')).toBeNull();
  });

  it('ruft beim Öffnen alle angebundenen Konten ab und zeigt das nur, solange es läuft', async () => {
    vi.useFakeTimers();
    try {
      const fixture = TestBed.createComponent(App);
      flushOverview(http);
      http.expectOne((r) => r.method === 'POST' && r.url === '/api/connections/refresh').flush({ running: true, accounts: [] });
      fixture.detectChanges();
      const pill = () => (fixture.nativeElement as HTMLElement).querySelector('[data-testid="refreshing"]');
      expect(pill()?.textContent).toContain('Aktualisiere');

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
