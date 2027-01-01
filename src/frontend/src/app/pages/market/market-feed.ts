import { DOCUMENT, DestroyRef, Signal, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { MarketApi, MarketView } from '../../core/api/market-api';
import { remembered } from '../../core/live/remembered';
import { whenVisible } from '../../core/live/visible';

/** So oft fragt die geöffnete Seite nach neuen Daten. */
const REFRESH_MS = 10 * 60_000;
/** Solange im Hintergrund geladen wird, erscheint neuer Stand in diesem Abstand. */
const LOADING_MS = 4_000;
/** Dauert es länger, seltener: Jede Antwort bringt alle Reihen noch einmal mit. */
const MOST_MS = 15_000;

export interface MarketFeed { view: Signal<MarketView | null>; failed: Signal<boolean>; /** Auch gestörte Quellen sofort neu fragen. */ refresh: () => void }

/** Es kommt gleich etwas Neues: Daten oder das Ergebnis eines weiteren Versuchs. */
const pending = (v: MarketView | null) => !!v && (v.refreshing || v.sources.some((s) => s.checking));

/** Marktdaten für eine geöffnete Seite: sofort der letzte Stand, dahinter laufend der neue. */
export function marketFeed(): MarketFeed {
  const [api, document] = [inject(MarketApi), inject(DOCUMENT)];
  const view = remembered<MarketView>('market');
  const failed = signal(false);
  let timer: ReturnType<typeof setTimeout> | undefined;
  let stop = () => undefined as void;
  let asked: Subscription | undefined;
  let wait = LOADING_MS;
  inject(DestroyRef).onDestroy(() => {
    clearTimeout(timer);
    stop();
    // Eine noch laufende Anfrage plante sonst nach dem Verlassen der Seite die nächste.
    asked?.unsubscribe();
  });

  const load = (request = api.refresh()): void => {
    clearTimeout(timer);
    stop();
    asked?.unsubscribe();
    asked = request.subscribe({
      next: (v) => {
        failed.set(false);
        view.set(v);
        timer = setTimeout(next, pending(v) ? wait : REFRESH_MS);
        wait = pending(v) ? Math.min(MOST_MS, wait * 1.5) : LOADING_MS;
      },
      error: () => {
        failed.set(true);
        timer = setTimeout(next, REFRESH_MS);
      },
    });
  };
  // Im Hintergrund liegende Seiten laden nicht nach.
  const next = (): void => {
    stop = whenVisible(document, () => load(pending(view()) ? api.view() : api.refresh()));
  };
  load();
  return { view, failed, refresh: () => load(api.refresh(true)) };
}
