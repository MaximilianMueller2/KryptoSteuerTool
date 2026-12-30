import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { el, setup, text } from '../../../testing';
import { worldsOf } from '../../../pages/market/testing';
import { CLOSE_MS, NavMenu, OPEN_MS } from './nav-menu';

describe('Hauptnavigation', () => {
  let backend: HttpTestingController;
  function open(url = '/') {
    const { create, http } = setup(NavMenu);
    backend = http;
    TestBed.inject(Router).resetConfig([{ path: '**', children: [] }]);
    const fixture = create();
    fixture.componentRef.setInput('url', url);
    fixture.detectChanges();
    return fixture;
  }
  const area = (f: ComponentFixture<NavMenu>, id: string) => (f.nativeElement as HTMLElement).querySelector(`[data-area="${id}"]`)!;
  function pointer(f: ComponentFixture<NavMenu>, id: string, type: string, wait: number, pointerType = 'mouse') {
    area(f, id).dispatchEvent(new PointerEvent(type, { pointerType }));
    vi.advanceTimersByTime(wait);
    f.detectChanges();
  }

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('klappt beim Überfahren die Unterpunkte auf und wechselt ohne Warten', () => {
    const f = open('/markt/krypto/prognose');
    pointer(f, 'market', 'pointerenter', OPEN_MS - 1);
    expect(el(f, 'menu-market')).toBeNull();
    vi.advanceTimersByTime(1);
    f.detectChanges();
    expect(text(f, 'column-crypto')).toMatch(/Krypto.*Marktlage.*Indikatoren.*Kursprognose.*Coin-Check/);
    expect(el(f, 'menu-crypto-forecast')?.getAttribute('aria-current')).toBe('page');
    expect(el(f, 'nav-market')?.getAttribute('aria-expanded')).toBe('true');
    pointer(f, 'market', 'pointerleave', 10);
    pointer(f, 'tax', 'pointerenter', 0);
    expect(el(f, 'menu-market')).toBeNull();
    expect(el(f, 'menu-tax-return')?.getAttribute('href')).toBe('/steuererklaerung');
    pointer(f, 'tax', 'pointerleave', CLOSE_MS);
    expect(el(f, 'menu-tax')).toBeNull();
  });

  it('nennt auch bei Vermögen und Finanzplan die Unterseiten mit ihrer Frage und lässt die Konten draußen', () => {
    const f = open('/cockpit?ansicht=verlauf');
    expect(el(f, 'nav-accounts')).toBeNull();
    pointer(f, 'wealth', 'pointerenter', OPEN_MS);
    expect(el(f, 'menu-wealth-history')?.getAttribute('aria-current')).toBe('page');
    expect(el(f, 'menu-wealth-history')?.getAttribute('href')).toBe('/cockpit?ansicht=verlauf');
    pointer(f, 'plan', 'pointerenter', 0);
    expect(el(f, 'menu-wealth')).toBeNull();
    expect(text(f, 'menu-plan-spending')).toContain('Wohin geht mein Geld');
    expect(el(f, 'menu-plan-now')?.getAttribute('href')).toBe('/finanzplan');
  });

  it('zeigt unter „Markt“ drei Spalten mit ihrer Lage und fragt sie nicht bei jedem Öffnen neu ab', () => {
    const f = open('/markt/aktien/lage');
    pointer(f, 'market', 'pointerenter', OPEN_MS);
    expect(text(f, 'column-stocks')).not.toContain('bullish');
    backend.expectOne('/api/market/worlds').flush({ worlds: worldsOf(), refreshing: false });
    f.detectChanges();
    expect(text(f, 'column-crypto')).toContain('eher bearish');
    expect(text(f, 'column-stocks')).toContain('bullish');
    expect(el(f, 'menu-stocks-now')?.getAttribute('aria-current')).toBe('page');
    expect(el(f, 'menu-commodities-now')?.getAttribute('href')).toBe('/markt/rohstoffe/lage');
    expect(el(f, 'menu-commodities-now')?.hasAttribute('aria-current')).toBe(false);
    expect(el(f, 'menu-market-overview')?.getAttribute('href')).toBe('/markt');
    pointer(f, 'market', 'pointerleave', CLOSE_MS);
    pointer(f, 'market', 'pointerenter', OPEN_MS);
    backend.expectNone('/api/market/worlds');
  });

  it('bleibt beim Antippen zu und schließt sich nach einem Klick', () => {
    const f = open();
    pointer(f, 'tax', 'pointerenter', 1000, 'touch');
    expect(el(f, 'menu-tax')).toBeNull();
    pointer(f, 'tax', 'pointerenter', OPEN_MS);
    expect(el(f, 'menu-tax-check')?.getAttribute('href')).toBe('/meldung/neu');
    el(f, 'menu-tax-check')!.click();
    f.detectChanges();
    expect(el(f, 'menu-tax')).toBeNull();
  });

  it('lässt sich mit der Tastatur bedienen', () => {
    const f = open();
    document.body.append(f.nativeElement);
    const key = (target: Element, name: string) => {
      target.dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true }));
      f.detectChanges();
      vi.advanceTimersByTime(0);
    };
    el(f, 'nav-tax')!.focus();
    key(el(f, 'nav-tax')!, 'ArrowDown');
    expect(document.activeElement).toBe(el(f, 'menu-tax-overview'));
    key(document.activeElement!, 'ArrowUp');
    expect(document.activeElement).toBe(el(f, 'menu-tax-return'));
    key(document.activeElement!, 'Escape');
    expect(el(f, 'menu-tax')).toBeNull();
    expect(document.activeElement).toBe(el(f, 'nav-tax'));

    key(el(f, 'nav-market')!, 'ArrowDown');
    key(document.activeElement!, 'ArrowUp');
    expect(document.activeElement).toBe(el(f, 'menu-crypto-coins'));
    key(document.activeElement!, 'ArrowRight');
    expect(document.activeElement).toBe(el(f, 'menu-stocks-check'));
    key(document.activeElement!, 'ArrowLeft');
    key(document.activeElement!, 'ArrowLeft');
    expect(document.activeElement).toBe(el(f, 'menu-commodities-forecast'));
  });
});
