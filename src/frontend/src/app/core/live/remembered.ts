import { Injectable, WritableSignal, effect, inject, signal } from '@angular/core';

/** Letzter Stand der Seiten, solange die App offen ist. Bleibt im Arbeitsspeicher, nichts davon wird im Browser abgelegt. */
@Injectable({ providedIn: 'root' })
export class LastSeen {
  readonly values = new Map<string, unknown>();
}

/** Signal, das beim Zurückkehren auf eine Seite sofort ihren letzten Stand zeigt; der neue lädt dahinter. */
export function remembered<T>(key: string): WritableSignal<T | null> {
  const { values } = inject(LastSeen);
  const state = signal((values.get(key) as T | undefined) ?? null);
  effect(() => {
    const value = state();
    if (value !== null) values.set(key, value);
  });
  return state;
}
