import { Signal, computed, effect, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import type { ClassId } from './areas';

const PARAM: Record<ClassId, string> = { crypto: 'coin', stocks: 'wert', commodities: 'wert' };
const keyOf = (kind: ClassId): string => `ks-wert-${kind}`;

/** Zuletzt gewählter Wert einer Klasse; `null`, wenn noch nie gewählt. */
export function lastValue(kind: ClassId): string | null {
  try {
    return localStorage.getItem(keyOf(kind));
  } catch {
    return null;
  }
}

export function rememberValue(kind: ClassId, id: string): void {
  try {
    localStorage.setItem(keyOf(kind), id);
  } catch {
    // Ohne Speicher gilt die Wahl nur auf dieser Seite.
  }
}

/** Gewählter Coin, Aktienmarkt oder Rohstoff: laut Adresse, sonst der zuletzt gewählte. So wandert die Wahl von Seite zu Seite mit. */
export function chosenValue(kind: ClassId): { id: Signal<string | null>; choose: (id: string) => void } {
  const [route, router] = [inject(ActivatedRoute), inject(Router)];
  const params = toSignal(route.queryParamMap, { requireSync: true });
  const given = computed(() => params().get(PARAM[kind]));
  effect(() => {
    const id = given();
    if (id) rememberValue(kind, id);
  });
  return {
    id: computed(() => given() ?? lastValue(kind)),
    choose: (id) => void router.navigate([], { relativeTo: route, queryParams: { [PARAM[kind]]: id }, queryParamsHandling: 'merge', replaceUrl: true }),
  };
}
