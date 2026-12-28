import { Signal, computed } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Observable, catchError, distinctUntilChanged, map, of, startWith, switchMap, tap } from 'rxjs';

export type Latest<T> = { state: 'ready'; data: T } | { state: 'loading' | 'failed'; data: null };

/**
 * Hintergrund zu einem Wert: lädt neu, wenn ein anderer gewählt ist oder es einen neuen Schlusskurs gibt. Beim selben Wert bleibt der alte Stand
 * bis zur Antwort stehen, damit Schaubild und Auswahl nicht verschwinden, während jemand hinsieht.
 */
export function latestOf<T>(asset: () => { id: string; day: string }, load: (id: string) => Observable<T>): Signal<Latest<T>> {
  let last: { id: string; value: Latest<T> } | null = null;
  const fetch = (key: string): Observable<Latest<T>> => {
    const [id] = key.split('|');
    const before = last?.id === id ? last.value : null;
    return load(id).pipe(
      map((data): Latest<T> => ({ state: 'ready', data })),
      tap((value) => (last = { id, value })),
      catchError(() => of<Latest<T>>(before ?? { state: 'failed', data: null })),
      startWith<Latest<T>>(before ?? { state: 'loading', data: null }),
    );
  };
  return toSignal(toObservable(computed(() => `${asset().id}|${asset().day}`)).pipe(distinctUntilChanged(), switchMap(fetch)), { initialValue: { state: 'loading', data: null } as Latest<T> });
}
