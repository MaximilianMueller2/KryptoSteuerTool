import { ActivatedRoute } from '@angular/router';
import { WorldId } from '../../../core/api/market-api';
import { el, setup, text } from '../../../testing';
import { marketView, signalOf } from '../testing';
import { WorldPage } from './world-page';

describe('Seite eines Markts', () => {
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
    expect([...page.querySelectorAll('[data-testid^="asset-"]')].map((a) => a.querySelector('a')?.getAttribute('href'))).toEqual(['/coins/XRP', '/coins/ETH']);
    expect(el(fixture, 'signal-ahead')).not.toBeNull();
    expect(el(fixture, 'world-gaps')).toBeNull();
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/altcoins');
    expect(el(fixture, 'world-og')?.getAttribute('aria-current')).toBe('page');
  });

  it('führt vom letzten Markt zu den Indikatoren', () => {
    const { fixture } = open('commodities');
    expect(text(fixture, 'asset-gold')).toContain('Fonds mit Goldbarren');
    expect(text(fixture, 'world-gaps')).toContain('Gerade ohne Silber, Öl, Dollar, Realzins, US-Konjunktur. Die Lage ist deshalb nur ein Teilbild.');
    expect(el(fixture, 'next-page')?.getAttribute('href')).toBe('/markt/indikatoren');
  });

  it('sagt, wenn Daten fehlen, und zeigt bei Altcoins trotzdem Dominanz und Season', () => {
    const { fixture } = open('alts', { signals: [signalOf({ id: 'season', area: 'altcoins' })] });
    expect(el(fixture, 'world-missing')).not.toBeNull();
    expect(el(fixture, 'world-summary')).toBeNull();
    expect(el(fixture, 'signal-season')).not.toBeNull();
  });
});
