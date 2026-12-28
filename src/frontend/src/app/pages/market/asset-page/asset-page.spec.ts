import { WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject } from 'rxjs';
import { AssetHistory, MarketView, WorldId } from '../../../core/api/market-api';
import { el, text } from '../../../testing';
import { driverOf, marketView, signalOf, storyOf, worldsOf } from '../testing';
import { ASSETS_MS, AssetPage } from './asset-page';

describe('Marktlage Aktien und Rohstoffe', () => {
  const params = new BehaviorSubject(convertToParamMap({}));
  const history = (id: string, name: string): AssetHistory => ({
    start: '2000-01-01', currency: 'EUR', monthly: false, asset: { id, name, values: { days: [0, 365], values: [50, 60] } }, compare: id === 'goods' || id === 'world' ? null : { id: 'goods', name: 'Rohstoffe gesamt', values: { days: [0, 365], values: [10, 9] } },
  });
  const quote = { id: 'gold', price: 3369.12, unit: 'Unze', change24h: 0.42, regular: false, atUtc: new Date().toISOString() };

  function open(world: WorldId, change: Parameters<typeof marketView>[0] = {}, ansicht?: string) {
    localStorage.clear();
    params.next(convertToParamMap(ansicht ? { ansicht } : {}));
    TestBed.configureTestingModule({ imports: [AssetPage], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: ActivatedRoute, useValue: { snapshot: { data: { world } }, queryParamMap: params } }] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(AssetPage);
    http.expectOne('/api/market/live').flush({ atUtc: quote.atUtc, assets: [quote] });
    http.expectOne('/api/market/refresh').flush(marketView(change));
    fixture.detectChanges();
    const pick = (wert: string) => { params.next(convertToParamMap({ wert, ansicht: 'genau' })); fixture.detectChanges(); };
    return { http, fixture, pick, page: fixture.nativeElement as HTMLElement };
  }

  it('beginnt mit Lage, Treibern und Landkarte und lädt den Hintergrund erst auf Wunsch', () => {
    const { http, fixture, page } = open('commodities');
    http.expectNone('/api/market/assets/goods/history');
    expect(text(fixture, 'verdict')).toBe('eher bearish');
    expect(text(fixture, 'world-gaps')).toContain('Gerade ohne Dollar, Realzins. Die Lage ist deshalb nur ein Teilbild.');
    expect(text(fixture, 'driver-money')).toContain('Dazu fehlen gerade Daten.');
    expect([...page.querySelectorAll('ks-asset-map h3')].map((h) => h.textContent)).toEqual(['Edelmetalle', 'Industriemetalle']);
    expect([...page.querySelectorAll('ks-view-tabs a')].map((a) => a.textContent?.trim())).toEqual(['Überblick', 'Ein Rohstoff genau', 'Vergleich']);
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/rohstoffe/indikatoren');
  });

  it('zeigt im Vergleich alle Werte, bei Aktien dazu die Tabelle', () => {
    const { http, fixture } = open('stocks', {}, 'vergleich');
    expect(el(fixture, 'asset-japan')).not.toBeNull();
    http.expectOne('/api/market/table').flush([]);
    expect(el(fixture, 'market-table')).not.toBeNull();
    TestBed.resetTestingModule();
    const goods = open('commodities', {}, 'vergleich');
    expect(el(goods.fixture, 'asset-gold')).not.toBeNull();
    expect(el(goods.fixture, 'market-table')).toBeNull();
  });

  it('färbt die Kacheln nach dem gewählten Zeitraum und nennt fehlende Angaben beim Namen', () => {
    const { fixture } = open('commodities');
    expect(text(fixture, 'tile-gold')).toBe('Gold+5,1 %3.369 € je Unze');
    expect(el(fixture, 'tile-gold')!.classList).toContain('up');
    expect(text(fixture, 'tile-copper')).toBe('Kupferkeine Angabe11.304 € je TonneÄnderung bis Nov.');
    expect(el(fixture, 'tile-copper')!.classList).not.toContain('down');
    el(fixture, 'map-year')!.click();
    fixture.detectChanges();
    expect(text(fixture, 'tile-gold')).toContain('−18,9 %');
    expect(el(fixture, 'tile-gold')!.classList).toContain('down');
    expect(el(fixture, 'tile-gold')!.getAttribute('href')).toContain('wert=gold&ansicht=genau');
  });

  it('zeigt den gewählten Wert mit laufendem Kurs und Vergleich und sagt, wenn die Börse zu ist', () => {
    const { http, fixture, pick, page } = open('commodities', {}, 'genau');
    http.expectOne('/api/market/assets/goods/history').flush(history('goods', 'Rohstoffe gesamt'));
    fixture.detectChanges();
    expect(text(fixture, 'asset-detail')).toContain('Rohstoffe gesamt');
    pick('gold');
    http.expectOne('/api/market/assets/gold/history').flush(history('gold', 'Gold'));
    fixture.detectChanges();
    expect(text(fixture, 'asset-price')).toBe('3.369 € je Unze');
    expect(text(fixture, 'asset-detail')).toMatch(/\+0,4 %.*in 24 Std\..*Live.*Vom Jahreshoch ?−25,2 %/);
    expect(text(fixture, 'asset-closed')).toContain('Terminkontrakt');
    expect([...page.querySelectorAll('[data-testid="line-toggle"]')].map((b) => b.textContent?.trim())).toEqual([expect.stringMatching(/^Gold/), expect.stringMatching(/^Rohstoffe gesamt/)]);
    pick('copper');
    expect(text(fixture, 'asset-stand')).toBe('Mittel im Nov. 2026');
    http.expectOne('/api/market/assets/copper/history').error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(el(fixture, 'asset-failed')).not.toBeNull();
  });

  it('zerlegt die Entwicklung und nennt Firmen, Branchen und Wirtschaft', () => {
    const { http, fixture, page } = open('stocks', {}, 'genau');
    http.expectOne('/api/market/assets/world/story').flush(storyOf());
    fixture.detectChanges();
    expect(text(fixture, 'asset-profile')).toMatch(/Autos und Banken\..*Der Leitzins steigt\..*Recherchiert am 28\.12\.2026/);
    expect(page.querySelectorAll('[data-testid="profile-hurts"] li')).toHaveLength(2);
    expect(el(fixture, 'profile-hold')).toBeNull();
    expect(text(fixture, 'part-price')).toBe('Kurs+30,3');
    expect(text(fixture, 'part-currency')).toBe('Währung−22,3');
    expect(text(fixture, 'part-total')).toBe('Zusammen in Euro+10,0 %');
    expect(text(fixture, 'split-currency')).toContain('Der Yen');
    el(fixture, 'split-month')!.click();
    fixture.detectChanges();
    expect(text(fixture, 'part-total')).toContain('+6,8 %');
    expect(text(fixture, 'composition')).toMatch(/162 Firmen\. Die zehn größten machen 30 % aus.*Toyota Motor.*Industrie/);
    expect(text(fixture, 'fact-dividend')).toContain('gemessen an früher eher günstig');
    expect(text(fixture, 'figure-li')).toContain('Abkühlung');
    expect(el(fixture, 'stock-level')).toBeNull();
    expect(page.querySelector('[data-testid="composition"] h3:nth-of-type(3)')).toBeNull();
  });

  it('zeigt bei Rohstoffen die Lager und sagt, wenn der Hintergrund fehlt', () => {
    const { http, fixture, pick } = open('commodities', {}, 'genau');
    http.expectOne('/api/market/assets/goods/story').error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(el(fixture, 'story-failed')).not.toBeNull();
    pick('copper');
    http.expectOne('/api/market/assets/copper/story').flush(storyOf({ id: 'oil', class: 'Commodities', splits: [], composition: null, figures: [], dividend: null, tie: null, stock: { day: '2026-12-18', value: 380_000, average: 420_000, percent: -9.5, years: 5 } }));
    fixture.detectChanges();
    expect(text(fixture, 'stock-level')).toMatch(/380 Mio\. Fass.*420 Mio\. Fass.*weniger als üblich/);
    expect(text(fixture, 'return-split')).toContain('Dafür fehlen gerade Kurse');
    expect(el(fixture, 'story-facts')).toBeNull();
  });

  it('erneuert die Kurse, solange die Seite offen ist', () => {
    vi.useFakeTimers();
    try {
      const { http, fixture } = open('commodities');
      vi.advanceTimersByTime(ASSETS_MS);
      http.expectOne('/api/market/live').flush({ atUtc: quote.atUtc, assets: [{ ...quote, price: 3400 }] });
      fixture.detectChanges();
      expect(text(fixture, 'tile-gold')).toContain('3.400 €');
    } finally {
      vi.useRealTimers();
    }
  });

  it('zeigt bei Aktien die Länder nach Regionen und was auf sie wirkt', () => {
    const { fixture, page } = open('stocks', { worlds: worldsOf().map((w) => (w.id === 'stocks' ? { ...w, signals: [signalOf({ id: 'rates', name: 'Zinsen' })], drivers: [driverOf({ id: 'money', name: 'Geldpolitik', position: -0.8, signals: ['rates', 'fehlt'], missing: ['Liquidität'] })] } : w)) });
    expect([...page.querySelectorAll('ks-asset-map h3')].map((h) => h.textContent)).toEqual(['Nordamerika', 'Asien und Pazifik']);
    expect(text(fixture, 'headline')).toBe('2 von 3 Märkten über dem 200-Tage-Schnitt');
    expect(text(fixture, 'driver-money')).toContain('bremst');
    expect((el(fixture, 'driver-money') as HTMLDetailsElement).open).toBe(false);
    expect(el(fixture, 'driver-money')!.querySelector('[data-testid="signal-rates"]')).not.toBeNull();
    expect(text(fixture, 'driver-money')).toContain('Gerade ohne Daten: Liquidität.');
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/aktien/indikatoren');
    expect(TestBed.inject(Router).url).toBe('/');
  });

  it('sagt, wenn alle Kurse fehlen', () => {
    const { fixture, page } = open('stocks', { worlds: worldsOf().map((w) => ({ ...w, score: null, index: null, assets: [] })) });
    expect(el(fixture, 'world-missing')).not.toBeNull();
    expect(page.querySelector('ks-asset-map')).toBeNull();
    expect(el(fixture, 'asset-detail')).toBeNull();
  });

  it('behält Zeitraum und Schaubild, wenn ein neuer Schlusskurs eintrifft', () => {
    const { http, fixture } = open('stocks', {}, 'genau');
    http.expectOne('/api/market/assets/world/story').flush(storyOf());
    http.expectOne('/api/market/assets/world/history').flush(history('world', 'Aktien weltweit'));
    fixture.detectChanges();
    el(fixture, 'split-month')!.click();
    const feed = (fixture.componentInstance as unknown as { feed: { view: WritableSignal<MarketView> } }).feed;
    const next = structuredClone(feed.view());
    next.worlds.forEach((w) => [...(w.index ? [w.index] : []), ...w.assets].forEach((a) => (a.day = '2027-01-04')));
    feed.view.set(next);
    fixture.detectChanges();
    expect(text(fixture, 'part-total')).toContain('+6,8 %');
    expect((fixture.nativeElement as HTMLElement).querySelector('ks-asset-detail ks-time-chart')).not.toBeNull();
    http.expectOne('/api/market/assets/world/story').flush(storyOf());
    fixture.detectChanges();
    expect(text(fixture, 'part-total')).toContain('+6,8 %');
  });
});
