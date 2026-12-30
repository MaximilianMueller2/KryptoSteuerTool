import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MENU_AREAS, areaOf, linkOf } from '../areas';

/**
 * Die fünf Hauptziele, sonst nichts: Unterseiten zeigt erst die zweite Leiste im jeweiligen Bereich.
 * Am Rechner stehen sie als Wörter in der Kopfzeile, auf dem Handy mit Symbol in einer festen Leiste am unteren Rand.
 */
@Component({ selector: 'ks-nav-menu', imports: [MatIconModule, RouterLink], templateUrl: './nav-menu.html', styleUrl: './nav-menu.scss' })
export class NavMenu {
  readonly url = input.required<string>();

  protected readonly areas = computed(() => MENU_AREAS.map((a) => ({ id: a.id, label: a.label, icon: a.icon, group: a.group, link: linkOf(a.tabs[0]), active: areaOf(this.url())?.id === a.id })));
  /** Die Startseite gehört zu keinem Bereich, steht aber als erster Punkt im Menü. */
  protected readonly home = computed(() => this.url().split(/[?#]/)[0] === '/');
}
