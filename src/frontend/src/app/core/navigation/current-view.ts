import { Signal, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';

/** Ansicht einer Seite, die zu viel für eine einzige Fläche zeigt. `question`: was man hier erfährt; `tone` färbt den Punkt davor. */
export interface PageView { id: string; label: string; question?: string; tone?: 'good' | 'neutral' | 'bad' }

/** Teil der Adresse, damit „Zurück“ und Verweise von anderen Seiten zur richtigen Ansicht führen. */
export const VIEW_PARAM = 'ansicht';

/** Gewählte Ansicht laut Adresse, sonst die erste. */
export function currentView(views: () => readonly PageView[]): Signal<string> {
  const params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });
  return computed(() => {
    const [all, id] = [views(), params().get(VIEW_PARAM)];
    return all.find((v) => v.id === id)?.id ?? all[0]?.id ?? '';
  });
}
