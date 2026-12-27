import { ComponentFixture } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { el, setup, text } from '../../../testing';
import { cards } from '../testing';
import { CoinsPage } from './coins-page';

const wealth = { groups: [{ class: 'Crypto', positions: [{ symbol: 'FTM', coin: 'FTM', valueEur: 10, quantity: 3, name: 'Fantom' }, { symbol: 'XYZ', coin: 'XYZ', valueEur: 2, quantity: 3, name: 'Xyz' }] }] };

describe('CoinsPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<CoinsPage>;
  const order = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid^="coin-"]')].map((e) => e.getAttribute('data-testid')!.slice(5));
  const click = (id: string) => { el(fixture, id)!.click(); fixture.detectChanges(); };

  function open(answer = true): void {
    const s = setup(CoinsPage);
    http = s.http;
    fixture = s.create();
    fixture.detectChanges();
    if (!answer) return;
    http.expectOne('/api/coins').flush(cards);
    http.expectOne('/api/wealth').flush(wealth);
    fixture.detectChanges();
  }

  it('zeigt die größten Coins zuerst und Coins ohne aktuelle Zahlen zuletzt', () => {
    open();
    expect(order()).toEqual(['BTC', 'NEU', 'S']);
    expect(text(fixture, 'coin-BTC')).toContain('Was BTC ist.');
    expect(el(fixture, 'coin-BTC')!.getAttribute('href')).toBe('/markt/coins/BTC');
  });

  it('sortiert nach dem, was wichtig ist', () => {
    open();
    click('want-Speed');
    click('want-Quantum');
    expect(order()).toEqual(['S', 'NEU', 'BTC']);
    expect(text(fixture, 'match-S')).toContain('4,5');
    click('want-Speed');
    click('want-Quantum');
    expect(order()).toEqual(['BTC', 'NEU', 'S']);
  });

  it('zeigt den eigenen Bestand samt Coins ohne Steckbrief', () => {
    open();
    click('show-held');
    expect(order()).toEqual(['S', 'XYZ']);
    expect(text(fixture, 'coin-XYZ')).toContain('Noch kein Steckbrief');
  });

  it('filtert nach Alter und findet frühere Kürzel', () => {
    open();
    click('show-new');
    expect(order()).toEqual(['NEU']);
    click('show-all');
    const input = el(fixture, 'search') as HTMLInputElement;
    input.value = 'ftm';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(order()).toEqual(['S']);
    input.value = 'gibtesnicht';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(text(fixture, 'none')).toContain('Kein Coin');
    expect(el(fixture, 'lookup')!.getAttribute('href')).toBe('/markt/coins/GIBTESNICHT');
  });

  it('bleibt ohne Cockpit nutzbar und meldet eine Störung', () => {
    open(false);
    http.expectOne('/api/wealth').error(new ProgressEvent('error'));
    http.expectOne('/api/coins').error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(text(fixture, 'error')).toContain('nicht geladen');
  });
});
