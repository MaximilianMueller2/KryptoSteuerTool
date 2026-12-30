import { Params } from '@angular/router';
import { areaOf, classOf, currentTab, linkOf, queryOf, titleOf } from '../areas';

/** Eine Stufe des Pfads; die letzte ist die Seite selbst und hat kein Ziel. */
export interface Crumb { label: string; link?: string; query?: Params }

/** Weg vom Überblick bis zur geöffneten Seite. `title`: Titel ihrer Adresse, `name`: was die Seite selbst nennt. Auf der Startseite leer. */
export function trailOf(url: string, title: string | null, name: string | null): Crumb[] {
  const path = url.split(/[?#]/)[0];
  if (path === '/' || path === '') return [];
  const trail: Crumb[] = [{ label: 'Überblick', link: '/' }];
  const own = name ?? title;
  const area = areaOf(url);
  if (!area) return own ? [...trail, { label: own }] : [];
  const kind = classOf(area, url);
  const tab = currentTab(kind ?? area, url);
  trail.push({ label: area.label, link: linkOf(area.tabs[0]) });
  if (kind) trail.push({ label: kind.label, link: linkOf(kind.tabs[0]) });
  if (tab && (kind || area.tabs.length > 1)) trail.push({ label: tab.label, link: linkOf(tab), query: queryOf(tab) });
  // Unter einer Seite des Menüs liegen weitere, etwa die Erklärung eines Jahres.
  if (own && (!tab || path !== linkOf(tab)) && (name || !tab || title !== titleOf(tab))) trail.push({ label: own });
  return trail.map((c, i) => (i === trail.length - 1 ? { label: c.label } : c));
}
