import { Signal, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { OVERVIEW, PageView, VIEW_PARAM } from '../../core/navigation/current-view';

const DEPOT: PageView = { id: 'depot', label: 'Streuung', question: 'Welche Firmen und Länder stecken in meinen Fonds und Aktien?' };

/** Ansichten der Seite „Vermögen“; die Streuung gibt es nur mit Wertpapieren. */
export const wealthViews = (securities: boolean): PageView[] => [
  { id: OVERVIEW, label: 'Überblick', question: 'Wie viel ist alles zusammen wert, und wo liegt es?' },
  { id: 'bestand', label: 'Bestand', question: 'Was besitze ich genau, und wann kann ich es steuerfrei verkaufen?' },
  { id: 'verlauf', label: 'Verlauf', question: 'Wie hat es sich entwickelt, und was kam rein oder ging raus?' },
  ...(securities ? [DEPOT] : []),
];

/** Ansicht, in der ein Abschnitt steht. Verweise nennen nur den Abschnitt, etwa „/cockpit#geldfluss“. */
export function viewOfSection(section: string | null): string {
  if (section === 'bestand' || section?.startsWith('bereich-')) return 'bestand';
  if (section === 'verlauf' || section === 'geldfluss') return 'verlauf';
  return section === 'depot' ? 'depot' : OVERVIEW;
}

/** Gewählte Ansicht: laut Adresse, sonst die mit dem genannten Abschnitt. */
export function currentWealthView(views: () => readonly PageView[]): Signal<string> {
  const route = inject(ActivatedRoute);
  const [params, section] = [toSignal(route.queryParamMap, { requireSync: true }), toSignal(route.fragment, { requireSync: true })];
  return computed(() => {
    const has = (id: string | null) => views().some((v) => v.id === id);
    const [named, holding] = [params().get(VIEW_PARAM), viewOfSection(section())];
    return has(named) ? named! : has(holding) ? holding : OVERVIEW;
  });
}
