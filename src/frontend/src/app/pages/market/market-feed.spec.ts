import { DestroyRef, EnvironmentInjector, createEnvironmentInjector, runInInjectionContext } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, Subject } from 'rxjs';
import { MarketApi, MarketView } from '../../core/api/market-api';
import { marketFeed } from './market-feed';

describe('marketFeed', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  const start = () => {
    const asked: Subject<MarketView>[] = [];
    const ask = (): Observable<MarketView> => {
      const next = new Subject<MarketView>();
      asked.push(next);
      return next;
    };
    TestBed.configureTestingModule({ providers: [{ provide: MarketApi, useValue: { refresh: ask, view: ask } }] });
    // Lebt und endet wie eine Seite.
    const page = createEnvironmentInjector([], TestBed.inject(EnvironmentInjector));
    const feed = runInInjectionContext(page, () => (page.get(DestroyRef), marketFeed()));
    return { asked, feed, leave: () => page.destroy() };
  };
  const answer = { refreshing: true } as MarketView;

  it('fragt nach dem Verlassen der Seite nicht weiter, auch wenn noch eine Antwort aussteht', () => {
    const t = start();
    t.leave();
    t.asked[0].next(answer);
    vi.advanceTimersByTime(60 * 60_000);
    expect(t.asked.length).toBe(1);
  });

  it('hat nach einem Klick auf „Aktualisieren“ nur eine Anfrage offen', () => {
    const t = start();
    t.feed.refresh();
    expect(t.asked[0].observed).toBe(false);
    t.asked[1].next(answer);
    vi.advanceTimersByTime(4_000);
    expect(t.asked.length).toBe(3);
  });
});
