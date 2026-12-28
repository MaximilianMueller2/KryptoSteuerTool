import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject } from 'rxjs';
import { AssetHistory, WorldId } from '../../../core/api/market-api';
import { el, text } from '../../../testing';
import { marketView, signalOf, worldsOf } from '../testing';
import { ASSETS_MS, AssetPage } from './asset-page';

describe('Marktlage Aktien und Rohstoffe', () => {
  const params = new BehaviorSubject(convertToParamMap({}));
  const history = (id: string, name: string): AssetHistory => ({
    start: '2000-01-01', currency: 'EUR', monthly: false, asset: { id, name, values: { days: [0, 365], values: [50, 60] } }, compare: id === 'goods' || id === 'world' ? null : { id: 'goods', name: 'Rohstoffe gesamt', values: { days: [0, 365], values: [10, 9] } },
  });
  const quote = { id: 'gold', price: 3369.12, unit: 'Feinunze', change24h: 0.42, regular: false, atUtc: new Date().toISOString() };

  function open(world: WorldId, change: Parameters<typeof marketView>[0] = {}) {
    params.next(convertToParamMap({}));
    TestBed.configureTestingModule({ imports: [AssetPage], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: ActivatedRoute, useValue: { snapshot: { data: { world } }, queryParamMap: params } }] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(AssetPage);
    http.expectOne('/api/market/live').flush({ atUtc: quote.atUtc, assets: [quote] });
    http.expectOne('/api/market/refresh').flush(marketView(change));
    fixture.detectChanges();
    const pick = (wert: string) => { params.next(convertToParamMap({ wert })); fixture.detectChanges(); };
    return { http, fixture, pick, page: fixture.nativeElement as HTMLElement };
  }

  it('beginnt mit der Lage, der Landkarte und dem Verlauf des ganzen Markts', () => {
    const { http, fixture, page } = open('commodities');
    http.expectOne('/api/market/assets/goods/history').flush(history('goods', 'Rohstoffe gesamt'));
    fixture.detectChanges();
    expect(text(fixture, 'verdict')).toBe('eher bearish');
    expect(text(fixture, 'world-gaps')).toContain('Gerade ohne Dollar, Realzins, US-Konjunktur. Die Lage ist deshalb nur ein Teilbild.');
    expect([...page.querySelectorAll('ks-asset-map h3')].map((h) => h.textContent)).toEqual(['Edelmetalle', 'Industriemetalle']);
    expect(text(fixture, 'asset-detail')).toContain('Rohstoffe gesamt');
    expect(page.querySelector('ks-time-chart')).not.toBeNull();
    expect((el(fixture, 'asset-table') as HTMLDetailsElement).open).toBe(false);
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/rohstoffe/indikatoren');
  });

  it('färbt die Kacheln nach dem gewählten Zeitraum und nennt fehlende Angaben beim Namen', () => {
    const { fixture } = open('commodities');
    expect(text(fixture, 'tile-gold')).toBe('Gold+5,1 %3.369 € je Feinunze');
    expect(el(fixture, 'tile-gold')!.classList).toContain('up');
    expect(text(fixture, 'tile-copper')).toBe('Kupferkeine Angabe11.304 € je TonneÄnderung bis Nov.');
    expect(el(fixture, 'tile-copper')!.classList).not.toContain('down');
    el(fixture, 'map-year')!.click();
    fixture.detectChanges();
    expect(text(fixture, 'tile-gold')).toContain('−18,9 %');
    expect(el(fixture, 'tile-gold')!.classList).toContain('down');
    expect(el(fixture, 'tile-gold')!.getAttribute('href')).toContain('wert=gold');
  });

  it('zeigt den gewählten Wert mit laufendem Kurs und Vergleich und sagt, wenn die Börse zu ist', () => {
    const { http, fixture, pick, page } = open('commodities');
    http.expectOne('/api/market/assets/goods/history');
    pick('gold');
    http.expectOne('/api/market/assets/gold/history').flush(history('gold', 'Gold'));
    fixture.detectChanges();
    expect(el(fixture, 'tile-gold')!.getAttribute('aria-current')).toBe('true');
    expect(text(fixture, 'asset-price')).toBe('3.369 € je Feinunze');
    expect(text(fixture, 'asset-detail')).toMatch(/\+0,4 %.*in 24 Std\..*Live.*Vom Jahreshoch ?−25,2 %/);
    expect(text(fixture, 'asset-closed')).toContain('Terminkontrakt');
    expect([...page.querySelectorAll('[data-testid="line-toggle"]')].map((b) => b.textContent?.trim())).toEqual([expect.stringMatching(/^Gold/), expect.stringMatching(/^Rohstoffe gesamt/)]);
    pick('copper');
    expect(text(fixture, 'asset-stand')).toBe('Mittel im Nov. 2026');
    http.expectOne('/api/market/assets/copper/history').error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(el(fixture, 'asset-failed')).not.toBeNull();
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
    const { fixture, page } = open('stocks', { worlds: worldsOf().map((w) => (w.id === 'stocks' ? { ...w, signals: [signalOf({ id: 'rates', name: 'Zinsen' })] } : w)) });
    expect([...page.querySelectorAll('ks-asset-map h3')].map((h) => h.textContent)).toEqual(['Nordamerika', 'Asien und Pazifik']);
    expect(text(fixture, 'headline')).toBe('2 von 3 Märkten über dem 200-Tage-Schnitt');
    expect(el(fixture, 'signal-rates')).not.toBeNull();
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/aktien/indikatoren');
    expect(TestBed.inject(Router).url).toBe('/');
  });

  it('sagt, wenn alle Kurse fehlen', () => {
    const { fixture, page } = open('stocks', { worlds: worldsOf().map((w) => ({ ...w, score: null, index: null, assets: [] })) });
    expect(el(fixture, 'world-missing')).not.toBeNull();
    expect(page.querySelector('ks-asset-map')).toBeNull();
    expect(el(fixture, 'asset-detail')).toBeNull();
  });
});
