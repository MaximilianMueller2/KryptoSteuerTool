import { Signal, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Params } from '@angular/router';
import { NAV_AREAS, NavArea, NavTab, currentTab, linkOf, nextTab, queryOf, titleOf } from './areas';
import { VIEW_PARAM } from './current-view';

/** Unterseite eines Bereichs, dessen Seiten sich eine Adresse teilen. `target`: Abschnitt, den die Adresse nennt. */
export function subPage(id: NavArea['id']): { tab: Signal<NavTab>; target: Signal<string | null> } {
  const area = NAV_AREAS.find((a) => a.id === id)!;
  const route = inject(ActivatedRoute);
  const [params, section] = [toSignal(route.queryParamMap, { requireSync: true }), toSignal(route.fragment, { requireSync: true })];
  const view = computed(() => params().get(VIEW_PARAM));
  const tab = computed(() => currentTab(area, `${area.tabs[0].path}?${VIEW_PARAM}=${encodeURIComponent(view() ?? '')}#${section() ?? ''}`)!);
  return { tab, target: computed(() => (tab().parts?.includes(view() ?? '') ? view() : null)) };
}

/** Verweis auf die Seite, mit der es nach dieser weitergeht. */
export function nextLink(tab: NavTab): { path: string; query: Params; title: string; about: string } | null {
  const next = nextTab(tab);
  return next && { path: linkOf(next), query: queryOf(next), title: titleOf(next), about: next.about };
}
