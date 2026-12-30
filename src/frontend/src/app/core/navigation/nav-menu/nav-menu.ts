import { NgTemplateOutlet } from '@angular/common';
import { Component, DOCUMENT, DestroyRef, ElementRef, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MarketApi, MarketWorld } from '../../api/market-api';
import { MENU_AREAS, NavArea, areaOf, classOf, linkOf, tabTargets } from '../areas';
import { classScore, verdict } from '../tone';
import { zoomOf } from '../../screen-zoom';

/** Kurz warten, damit beim Vorbeifahren nichts aufklappt und der Weg ins Menü nicht genau sein muss. */
export const OPEN_MS = 80;
export const CLOSE_MS = 180;
/** Breite des Menüs mit einer und mit drei Spalten, wie in der scss. */
const [PANEL_WIDTH, WIDE_WIDTH] = [330, 860];
/** So lange gilt die Lage neben den Anlageklassen. */
const TONES_MS = 5 * 60_000;

/**
 * Hauptbereiche; hat einer mehrere Seiten, klappt beim Überfahren mit der Maus das Menü dazu auf. „Markt“ zeigt je Anlageklasse eine Spalte mit ihrer Lage.
 * Mit der Tastatur öffnet Pfeil nach unten, links und rechts wechseln die Spalte; auf dem Handy führt Antippen direkt hin.
 */
@Component({
  selector: 'ks-nav-menu',
  imports: [MatIconModule, NgTemplateOutlet, RouterLink],
  templateUrl: './nav-menu.html',
  styleUrl: './nav-menu.scss',
  host: { '(document:keydown.escape)': 'escape()', '(focusout)': 'focusOut($event)' },
})
export class NavMenu {
  readonly url = input.required<string>();
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly document = inject(DOCUMENT);
  private readonly market = inject(MarketApi);
  private timer: ReturnType<typeof setTimeout> | undefined;
  private readonly worlds = signal<MarketWorld[]>([]);
  private asked = 0;

  protected readonly open = signal<NavArea['id'] | null>(null);
  /** Verschiebt das Menü nach links, wenn es sonst über den Rand ragte. */
  protected readonly shift = signal(0);
  protected readonly areas = computed(() => MENU_AREAS.map((a) => {
    const kinds = (a.classes ?? []).map((c) => {
      const score = classScore(this.worlds(), c);
      // Außerhalb der Klasse ist keine ihrer Seiten offen.
      return { ...c, targets: tabTargets(c, classOf(a, this.url()) === c ? this.url() : ''), verdict: score === null ? null : verdict(score) };
    });
    return { ...a, link: linkOf(a.tabs[0]), active: areaOf(this.url())?.id === a.id, targets: a.tabs.length > 1 || kinds.length ? tabTargets(a, this.url()) : [], kinds };
  }));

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
      const columns = this.columns(id);
      const items = columns.find((c) => c.includes(this.document.activeElement as HTMLElement)) ?? columns[0];
      const at = items?.indexOf(this.document.activeElement as HTMLElement) ?? -1;
      items?.[at < 0 ? 0 : (at + step + items.length) % items.length]?.focus();
    });
  }

  /** Links und rechts wechseln in die Spalte daneben, möglichst auf gleicher Höhe. */
  protected side(e: Event, id: NavArea['id'], step: 1 | -1): void {
    const columns = this.columns(id);
    const at = columns.findIndex((c) => c.includes(this.document.activeElement as HTMLElement));
    if (columns.length < 2 || at < 0) return;
    e.preventDefault();
    const next = columns[(at + step + columns.length) % columns.length];
    next[Math.min(columns[at].indexOf(this.document.activeElement as HTMLElement), next.length - 1)]?.focus();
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

  private columns(id: NavArea['id']): HTMLElement[][] {
    return [...this.host.querySelectorAll(`[data-area="${id}"] ul`)].map((ul) => [...ul.querySelectorAll<HTMLElement>('.item')]);
  }

  private hasMenu(id: NavArea['id']): boolean {
    return this.areas().some((a) => a.id === id && a.targets.length > 0);
  }

  private show(id: NavArea['id']): void {
    const zoom = zoomOf(this.host);
    const left = (this.host.querySelector(`[data-area="${id}"]`)?.getBoundingClientRect().left ?? 0) / zoom;
    const wide = MENU_AREAS.some((a) => a.id === id && a.classes);
    this.shift.set(Math.max(12 - left, Math.min(0, (this.document.defaultView?.innerWidth ?? 0) / zoom - 12 - (wide ? WIDE_WIDTH : PANEL_WIDTH) - left)));
    if (wide) this.loadTones();
    this.open.set(id);
  }

  /** Die Lage wird erst geholt, wenn jemand das Menü öffnet. */
  private loadTones(): void {
    if (Date.now() - this.asked < TONES_MS) return;
    this.asked = Date.now();
    this.market.worlds().subscribe({ next: (v) => this.worlds.set(v.worlds), error: () => (this.asked = 0) });
  }
}
