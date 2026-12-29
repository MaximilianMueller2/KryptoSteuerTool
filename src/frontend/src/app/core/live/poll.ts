import { DOCUMENT, DestroyRef, inject } from '@angular/core';
import { Observable, finalize } from 'rxjs';
import { whenVisible } from './visible';

/**
 * Fragt regelmäßig nach, solange die Seite sichtbar ist und die Komponente lebt; war sie verborgen, sofort beim Zurückkehren. Die nächste Anfrage beginnt erst nach der Antwort auf die vorige;
 * Fehler bleiben still, weil die Anzeige selbst zeigt, wie alt ihr Stand ist.
 */
export function poll<T>(everyMs: number, request: () => Observable<T> | null, next: (value: T) => void): void {
  const document = inject(DOCUMENT);
  let timer: ReturnType<typeof setTimeout> | undefined;
  let stop = () => undefined as void;
  let alive = true;
  const later = () => {
    if (alive) timer = setTimeout(() => (stop = whenVisible(document, ask)), everyMs);
  };
  const ask = () => {
    const open = request();
    if (!open) later();
    else open.pipe(finalize(later)).subscribe({ next: (v) => alive && next(v), error: () => undefined });
  };
  later();
  inject(DestroyRef).onDestroy(() => {
    alive = false;
    clearTimeout(timer);
    stop();
  });
}
