import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { setup } from '../../../testing';
import { Crumbs } from './crumbs';
import { namePage } from './page-name';
import { trailOf } from './trail';

@Component({ template: '' })
class Named { constructor() { namePage(() => 'Bitcoin'); } }

describe('Pfad über der Seite', () => {
  const labels = (url: string, title: string | null = null, name: string | null = null) => trailOf(url, title, name).map((c) => c.label).join(' > ');

  it('nennt jede Stufe vom Überblick bis zur Seite', () => {
    expect(labels('/')).toBe('');
    expect(labels('/konten', 'Konten')).toBe('Überblick > Konten');
    expect(labels('/konten/finden', 'Passende Börse finden')).toBe('Überblick > Konten > Passende Börse finden');
    expect(labels('/cockpit?ansicht=verlauf', 'Vermögen')).toBe('Überblick > Vermögen > Verlauf');
    expect(labels('/finanzplan?ansicht=regelmaessig', 'Finanzplan')).toBe('Überblick > Finanzplan > Ausgaben');
    expect(labels('/meldung/neu?jahr=2025', 'Krypto prüfen')).toBe('Überblick > Steuer > Krypto prüfen');
    expect(labels('/markt/krypto/lage/og-coins', 'Marktlage OG-Coins')).toBe('Überblick > Markt > Krypto > Marktlage > Marktlage OG-Coins');
    expect(labels('/daten', 'Deine Daten')).toBe('Überblick > Deine Daten');
  });

  it('nimmt den Namen der Seite, sobald sie ihn kennt, und wiederholt vorher nichts', () => {
    expect(labels('/steuererklaerung/x', 'Steuererklärung')).toBe('Überblick > Steuer > Steuererklärung');
    expect(labels('/steuererklaerung/x', 'Steuererklärung', 'Steuererklärung 2025')).toBe('Überblick > Steuer > Steuererklärung > Steuererklärung 2025');
  });

  it('verweist auf jede Stufe außer der eigenen Seite', () => {
    expect(trailOf('/finanzplan?ansicht=ausgaben', 'Finanzplan', null)).toEqual([{ label: 'Überblick', link: '/' }, { label: 'Finanzplan', link: '/finanzplan' }, { label: 'Ausgaben' }]);
  });

  it('zeigt den Namen, den die Seite nennt, bis sie geschlossen wird', () => {
    const fixture = setup(Crumbs, []).create();
    TestBed.inject(Router).resetConfig([{ path: '**', children: [] }]);
    fixture.componentRef.setInput('url', '/markt/krypto/coins/BTC');
    const page = TestBed.createComponent(Named);
    page.detectChanges();
    fixture.detectChanges();
    const here = () => (fixture.nativeElement as HTMLElement).querySelector('[aria-current="page"]')?.textContent;
    expect(here()).toBe('Bitcoin');
    page.destroy();
    fixture.detectChanges();
    expect(here()).toBe('Coin-Check');
  });
});
