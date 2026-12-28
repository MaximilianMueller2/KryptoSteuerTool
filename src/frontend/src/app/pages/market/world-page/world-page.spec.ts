import { ActivatedRoute } from '@angular/router';
import { WorldId } from '../../../core/api/market-api';
import { el, setup, text } from '../../../testing';
import { marketView, signalOf } from '../testing';
import { WorldPage } from './world-page';

describe('Marktlage von OG-Coins und Altcoins', () => {
  function open(world: WorldId, change: Parameters<typeof marketView>[0] = {}) {
    const { http, create } = setup(WorldPage, [{ provide: ActivatedRoute, useValue: { snapshot: { data: { world } } } }]);
    const fixture = create();
    http.expectOne('/api/market/refresh').flush(marketView(change));
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    return { fixture, page };
  }

  it('zeigt Lage, Bestandteile und was darauf wirkt; Coins führen zum Steckbrief', () => {
    const { fixture, page } = open('og');
    expect(text(fixture, 'verdict')).toBe('bearish');
    expect(text(fixture, 'headline')).toBe('1 von 2 Coins über dem 200-Tage-Schnitt');
    expect(page.querySelector('.drivers')?.textContent).toContain('Geparktes Geld');
    expect([...page.querySelectorAll('[data-testid^="asset-"]')].map((a) => a.querySelector('a')?.getAttribute('href'))).toEqual(['/markt/krypto/coins/XRP', '/markt/krypto/coins/ETH']);
    expect(el(fixture, 'signal-ahead')).not.toBeNull();
    expect(el(fixture, 'world-gaps')).toBeNull();
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/krypto/lage/altcoins');
    expect([...page.querySelectorAll('ks-world-switch a')].map((a) => a.getAttribute('href'))).toEqual(['/markt/krypto/lage', '/markt/krypto/lage/og-coins', '/markt/krypto/lage/altcoins']);
    expect(el(fixture, 'world-og')?.getAttribute('aria-current')).toBe('page');
  });

  it('sagt, wenn Daten fehlen, und zeigt bei Altcoins trotzdem Dominanz und Season', () => {
    const { fixture } = open('alts', { signals: [signalOf({ id: 'season', area: 'altcoins' })] });
    expect(el(fixture, 'world-missing')).not.toBeNull();
    expect(el(fixture, 'world-summary')).toBeNull();
    expect(el(fixture, 'signal-season')).not.toBeNull();
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/krypto/indikatoren');
  });
});
