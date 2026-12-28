import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { el, setup, text } from '../../../testing';
import { CLOSE_MS, NavMenu, OPEN_MS } from './nav-menu';

describe('Hauptnavigation', () => {
  function open(url = '/') {
    const { create } = setup(NavMenu);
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
    const f = open('/markt/prognose');
    pointer(f, 'market', 'pointerenter', OPEN_MS - 1);
    expect(el(f, 'menu-market')).toBeNull();
    vi.advanceTimersByTime(1);
    f.detectChanges();
    expect(text(f, 'menu-market')).toMatch(/Marktlage.*Bitcoin-Indikatoren.*Kursprognose/);
    expect(el(f, 'menu-market-forecast')?.getAttribute('aria-current')).toBe('page');
    expect(el(f, 'nav-market')?.getAttribute('aria-expanded')).toBe('true');
    pointer(f, 'market', 'pointerleave', 10);
    pointer(f, 'tax', 'pointerenter', 0);
    expect(el(f, 'menu-market')).toBeNull();
    expect(el(f, 'menu-tax-return')?.getAttribute('href')).toBe('/steuererklaerung');
    pointer(f, 'tax', 'pointerleave', CLOSE_MS);
    expect(el(f, 'menu-tax')).toBeNull();
  });

  it('klappt nichts auf, wo es nur eine Seite gibt', () => {
    const f = open();
    for (const id of ['accounts', 'wealth', 'coins']) {
      pointer(f, id, 'pointerenter', OPEN_MS);
      expect(el(f, `menu-${id}`), id).toBeNull();
      expect(area(f, id).querySelector('.caret'), id).toBeNull();
      expect(el(f, `nav-${id}`)?.hasAttribute('aria-expanded'), id).toBe(false);
    }
    pointer(f, 'tax', 'pointerenter', OPEN_MS);
    pointer(f, 'wealth', 'pointerenter', 0);
    expect(el(f, 'menu-tax')).toBeNull();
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
  });
});
