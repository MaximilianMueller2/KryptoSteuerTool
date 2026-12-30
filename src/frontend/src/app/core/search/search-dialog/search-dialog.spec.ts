import { TestBed } from '@angular/core/testing';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { Subject } from 'rxjs';
import { el, setup } from '../../../testing';
import { card } from '../../../pages/coins/testing';
import { TextSize } from '../../text-size/text-size';
import { SearchDialog } from './search-dialog';

describe('Suchfenster', () => {
  function open() {
    const close = vi.fn();
    const closed = new Subject<void>();
    const { http, create } = setup(SearchDialog, [{ provide: MatDialogRef, useValue: { close, afterClosed: () => closed } }]);
    TestBed.inject(Router).resetConfig([{ path: '**', children: [] }]);
    const fixture = create();
    http.expectOne('/api/coins').flush([card('SOL', [1, 1, 1, 1, 1, 1, 1], { name: 'Solana' })]);
    fixture.detectChanges();
    const input = el(fixture, 'search-input') as HTMLInputElement;
    const type = (value: string) => { input.value = value; input.dispatchEvent(new Event('input')); fixture.detectChanges(); };
    const key = (name: string) => { input.dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true })); fixture.detectChanges(); };
    const hits = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="search-hit"]')];
    return { fixture, close, closed, type, key, hits };
  }

  it('zeigt zuerst alle Seiten mit ihrer Frage', () => {
    const { hits } = open();
    expect(hits()[0].textContent).toContain('Welche Banken, Börsen und Broker sind dabei');
    expect(hits().map((h) => h.getAttribute('href'))).toEqual(['/konten', '/cockpit', '/cockpit?ansicht=bestand', '/cockpit?ansicht=verlauf', '/cockpit?ansicht=depot', '/finanzplan', '/finanzplan?ansicht=ausgaben', '/finanzplan?ansicht=sparrate', '/finanzplan?ansicht=ziele', '/finanzplan?ansicht=bilanz', '/finanzplan?ansicht=monat', '/finanzplan?ansicht=frage', '/steuer', '/meldung/neu', '/steuer/wertpapiere', '/steuererklaerung', '/markt', '/markt/wissen', '/markt/krypto/lage', '/markt/krypto/indikatoren', '/markt/krypto/prognose', '/markt/krypto/coins', '/markt/aktien/lage', '/markt/aktien/indikatoren', '/markt/aktien/prognose', '/markt/aktien/check', '/markt/rohstoffe/lage', '/markt/rohstoffe/indikatoren', '/markt/rohstoffe/prognose']);
  });

  it('öffnet die Auswahl der Schriftgröße, ohne die Seite zu wechseln', () => {
    const { type, key, close } = open();
    const before = TestBed.inject(Router).url;
    type('größere schrift');
    expect(TestBed.inject(TextSize).open()).toBe(false);
    type('schrift');
    key('Enter');
    expect(close).toHaveBeenCalled();
    expect(TestBed.inject(TextSize).open()).toBe(true);
    expect(TestBed.inject(Router).url).toBe(before);
  });

  it('führt zur Einrichtung der KI, sobald das Suchfenster zu ist', async () => {
    const { type, key, close, closed } = open();
    const dialog = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({} as never);
    type('ki verbinden');
    key('Enter');
    expect(close).toHaveBeenCalled();
    expect(dialog).not.toHaveBeenCalled();
    closed.next();
    await vi.waitFor(() => expect(dialog).toHaveBeenCalledTimes(1));
  });

  it('findet Coins und Ansichten und öffnet die Auswahl mit der Tastatur', async () => {
    const { type, key, hits, close } = open();
    type('sol');
    expect(hits().map((h) => h.getAttribute('href'))).toContain('/markt/krypto/coins/SOL');
    type('günstige zonen');
    key('ArrowDown');
    key('ArrowUp');
    expect(hits()[0].getAttribute('aria-selected')).toBe('true');
    key('Enter');
    expect(close).toHaveBeenCalled();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/markt/krypto/prognose?ansicht=kaufen'));
  });

  it('bietet für unbekannte Kürzel das Nachschlagen an und sagt sonst, dass nichts passt', () => {
    const { fixture, type, hits } = open();
    type('gibtesnicht');
    expect(hits().map((h) => h.getAttribute('href'))).toEqual(['/markt/krypto/coins/GIBTESNICHT']);
    type('gibt es nicht!');
    expect(hits()).toEqual([]);
    expect((fixture.nativeElement as HTMLElement).querySelector('.none')).not.toBeNull();
  });
});
