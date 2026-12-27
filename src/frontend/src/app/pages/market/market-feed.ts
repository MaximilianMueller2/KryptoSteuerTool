import { DOCUMENT, DestroyRef, Signal, inject, signal } from '@angular/core';
import { MarketApi, MarketView } from '../../core/api/market-api';
import { remembered } from '../../core/live/remembered';

/** So oft fragt die geöffnete Seite nach neuen Daten. */
const REFRESH_MS = 10 * 60_000;
/** Solange im Hintergrund geladen wird, erscheint neuer Stand in diesem Abstand. */
const LOADING_MS = 4_000;

export interface MarketFeed { view: Signal<MarketView | null>; failed: Signal<boolean>; refresh: () => void }

/** Marktdaten für eine geöffnete Seite: sofort der letzte Stand, dahinter laufend der neue. */
export function marketFeed(): MarketFeed {
  const [api, document] = [inject(MarketApi), inject(DOCUMENT)];
  const view = remembered<MarketView>('market');
  const failed = signal(false);
  let timer: ReturnType<typeof setTimeout> | undefined;
  inject(DestroyRef).onDestroy(() => clearTimeout(timer));

  const load = (request = api.refresh()): void => {
    clearTimeout(timer);
    request.subscribe({
      next: (v) => {
        failed.set(false);
        view.set(v);
        timer = setTimeout(next, v.refreshing ? LOADING_MS : REFRESH_MS);
      },
      error: () => {
        failed.set(true);
        timer = setTimeout(next, REFRESH_MS);
      },
    });
  };
  const next = (): void => {
    // Im Hintergrund liegende Seiten laden nicht nach.
    if (document.visibilityState !== 'visible') timer = setTimeout(next, LOADING_MS);
    else load(view()?.refreshing ? api.view() : api.refresh());
  };
  load();
  return { view, failed, refresh: () => load() };
}
