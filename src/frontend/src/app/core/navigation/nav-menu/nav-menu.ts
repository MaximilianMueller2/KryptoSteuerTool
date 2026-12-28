import { Component, DOCUMENT, DestroyRef, ElementRef, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { NAV_AREAS, NavArea, areaOf, linkOf, tabTargets } from '../areas';

/** Kurz warten, damit beim Vorbeifahren nichts aufklappt und der Weg ins Menü nicht genau sein muss. */
export const OPEN_MS = 80;
export const CLOSE_MS = 180;
const PANEL_WIDTH = 330;

/** Hauptbereiche; hat einer mehrere Seiten, klappt beim Überfahren mit der Maus das Menü dazu auf. Mit der Tastatur öffnet Pfeil nach unten, auf dem Handy führt Antippen direkt hin. */
@Component({
  selector: 'ks-nav-menu',
  imports: [RouterLink, MatIconModule],
  templateUrl: './nav-menu.html',
  styleUrl: './nav-menu.scss',
  host: { '(document:keydown.escape)': 'escape()', '(focusout)': 'focusOut($event)' },
})
export class NavMenu {
  readonly url = input.required<string>();
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly document = inject(DOCUMENT);
  private timer: ReturnType<typeof setTimeout> | undefined;

  protected readonly open = signal<NavArea['id'] | null>(null);
  /** Verschiebt das Menü nach links, wenn es sonst über den Rand ragte. */
  protected readonly shift = signal(0);
  protected readonly areas = computed(() => NAV_AREAS.map((a) => ({ ...a, link: linkOf(a.tabs[0]), active: areaOf(this.url())?.id === a.id, targets: a.tabs.length > 1 ? tabTargets(a, this.url()) : [] })));

  /** Die Startseite gehört zu keinem Bereich, steht aber als erster Punkt im Menü. */
  protected readonly home = computed(() => this.url().split(/[?#]/)[0] === '/');

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected enter(e: PointerEvent, id: NavArea['id'] | null): void {
    if (e.pointerType === 'touch') return;
    clearTimeout(this.timer);
    // Ist schon ein Menü offen, wechselt es ohne Verzögerung.
    if (!id || !this.hasMenu(id)) this.open.set(null);
    else if (this.open()) this.show(id);
    else this.timer = setTimeout(() => this.show(id), OPEN_MS);
  }

  protected leave(e: PointerEvent): void {
    if (e.pointerType === 'touch') return;
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.open.set(null), CLOSE_MS);
  }

  protected close(): void {
    clearTimeout(this.timer);
    this.open.set(null);
  }

  /** Pfeiltasten öffnen das Menü und wandern darin. */
  protected arrow(e: Event, id: NavArea['id'], step: 1 | -1): void {
    if (!this.hasMenu(id)) return;
    e.preventDefault();
    this.show(id);
    setTimeout(() => {
      const items = [...this.host.querySelectorAll<HTMLElement>(`[data-area="${id}"] .item`)];
      const at = items.indexOf(this.document.activeElement as HTMLElement);
      items[at < 0 ? 0 : (at + step + items.length) % items.length]?.focus();
    });
  }

  protected escape(): void {
    const id = this.open();
    if (!id) return;
    const inside = this.host.contains(this.document.activeElement);
    this.close();
    if (inside) this.host.querySelector<HTMLElement>(`[data-area="${id}"] .nav-link`)?.focus();
  }

  protected focusOut(e: FocusEvent): void {
    if (e.relatedTarget && !this.host.contains(e.relatedTarget as Node)) this.close();
  }

  private hasMenu(id: NavArea['id']): boolean {
    return this.areas().some((a) => a.id === id && a.targets.length > 0);
  }

  private show(id: NavArea['id']): void {
    const left = this.host.querySelector(`[data-area="${id}"]`)?.getBoundingClientRect().left ?? 0;
    this.shift.set(Math.min(0, (this.document.defaultView?.innerWidth ?? 0) - 12 - PANEL_WIDTH - left));
    this.open.set(id);
  }
}
