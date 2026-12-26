import { DOCUMENT, DestroyRef, inject } from '@angular/core';
import { Observable, finalize } from 'rxjs';

/**
 * Fragt regelmäßig nach, solange die Seite sichtbar ist und die Komponente lebt. Die nächste Anfrage beginnt erst nach der Antwort auf die vorige;
 * Fehler bleiben still, weil die Anzeige selbst zeigt, wie alt ihr Stand ist.
 */
export function poll<T>(everyMs: number, request: () => Observable<T> | null, next: (value: T) => void): void {
  const document = inject(DOCUMENT);
  let timer: ReturnType<typeof setTimeout> | undefined;
  let alive = true;
  const later = () => {
    if (alive) timer = setTimeout(ask, everyMs);
  };
  const ask = () => {
    const open = document.visibilityState === 'visible' ? request() : null;
    if (!open) later();
    else open.pipe(finalize(later)).subscribe({ next: (v) => alive && next(v), error: () => undefined });
  };
  later();
  inject(DestroyRef).onDestroy(() => {
    alive = false;
    clearTimeout(timer);
  });
}
