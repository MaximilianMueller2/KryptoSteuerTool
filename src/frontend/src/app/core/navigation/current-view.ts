import { Signal, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';

/** Ansicht einer Seite, die zu viel für eine einzige Fläche zeigt. `question`: was man hier erfährt; `tone` färbt den Punkt davor; `parts`: verwandte Teile, die dort als Abschnitte untereinander stehen. */
export interface PageView { id: string; label: string; question?: string; tone?: 'good' | 'neutral' | 'bad'; parts?: readonly PageView[] }

/** Teil der gewählten Ansicht. `framed`: mit eigener Überschrift; `fixed`: sie klappt nicht, der Teil steht immer offen; `target`: die Adresse nennt genau ihn. */
export interface ShownPart extends PageView { framed: boolean; fixed: boolean; open: boolean; target: boolean }

/** Der Überblick steht immer offen und braucht keine Überschrift. */
export const OVERVIEW = 'ueberblick';

/** Fasst verwandte Teile zu einer Ansicht zusammen. Sie heißt in der Adresse wie ihr erster Teil, damit alte Verweise gelten; ohne Teile entfällt sie. */
export const grouped = (label: string, parts: readonly PageView[], question?: string): PageView[] => (parts.length ? [{ id: parts[0].id, label, question, parts }] : []);

/** Alle Teile aller Ansichten in ihrer Reihenfolge. */
export const partsOf = (views: readonly PageView[]): PageView[] => views.flatMap((v) => v.parts ?? [v]);

/** Teil der Adresse, damit „Zurück“ und Verweise von anderen Seiten zur richtigen Ansicht führen. */
export const VIEW_PARAM = 'ansicht';

const holds = (v: PageView, id: string | null): boolean => v.id === id || !!v.parts?.some((p) => p.id === id);

/** Gewählte Ansicht laut Adresse, sonst die erste. Nennt die Adresse einen Teil, ist es die Ansicht, in der er steht. */
export function currentView(views: () => readonly PageView[]): Signal<string> {
  const params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });
  return computed(() => {
    const [all, id] = [views(), params().get(VIEW_PARAM)];
    return all.find((v) => holds(v, id))?.id ?? all[0]?.id ?? '';
  });
}

/** Teile der gewählten Ansicht. Zwei stehen beide offen: Ein einzelnes Klappfeld sieht aus wie eine leere Zeile. Ab drei klappen sie, offen ist der aus der Adresse, sonst der erste; mit `closed` keiner. */
export function currentParts(views: () => readonly PageView[], closed = false): Signal<ShownPart[]> {
  const params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });
  return computed(() => {
    const [all, id] = [views(), params().get(VIEW_PARAM)];
    const view = all.find((v) => holds(v, id)) ?? all[0];
    const parts = view?.parts ?? (view ? [view] : []);
    const fixed = !closed && parts.length < 3;
    const wanted = parts.some((p) => p.id === id) ? id : closed ? null : parts[0]?.id;
    return parts.map((p, i) => ({ ...p, framed: (closed || parts.length > 1) && p.id !== OVERVIEW, fixed, open: fixed || p.id === wanted || p.id === OVERVIEW, target: p.id === id && (closed || i > 0) }));
  });
}
