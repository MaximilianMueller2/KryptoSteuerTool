import { DOCUMENT, DestroyRef, inject } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { whenVisible } from './visible';

const AGAIN_MS = 2000;
/** Danach gilt auch eine unvollständige Antwort: Eine Quelle ist dann wohl gestört. */
const TRIES = 20;

/**
 * Das Backend wartet nie lange auf fremde Quellen und meldet lieber, dass noch etwas fehlt. Hier wird dann nachgefragt, bis alles da ist.
 * `partial`: Auch Unvollständiges schon zeigen. Zurück kommt die Funktion, die jede Antwort entgegennimmt.
 */
export function followUp<T>(open: (value: T) => boolean, request: () => Observable<T>, take: (value: T) => void, partial = true): (value: T) => void {
  const document = inject(DOCUMENT);
  let left = TRIES;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let stop = () => undefined as void;
  let asked: Subscription | undefined;
  let alive = true;
  // Ein Zeitgeber läuft nur, solange noch etwas fehlt.
  const later = () => {
    clearTimeout(timer);
    stop();
    if (alive) timer = setTimeout(() => (stop = whenVisible(document, () => (asked = request().subscribe({ next: accept, error: later })))), AGAIN_MS);
  };
  const accept = (value: T) => {
    const again = open(value) && left-- > 0;
    clearTimeout(timer);
    stop();
    asked?.unsubscribe();
    if (again) later();
    else left = TRIES;
    if (!again || partial) take(value);
  };
  inject(DestroyRef).onDestroy(() => {
    alive = false;
    clearTimeout(timer);
    stop();
    asked?.unsubscribe();
  });
  return accept;
}
