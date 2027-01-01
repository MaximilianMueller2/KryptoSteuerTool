import { Component, DestroyRef, ElementRef, afterRenderEffect, computed, effect, inject, input, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PageView, VIEW_PARAM } from '../current-view';
import { PageViews } from '../page-views';

/** Höhe der mitlaufenden Kopfzeile, unter der eine Ansicht beginnt. */
const barHeight = (e: HTMLElement): number => parseFloat(getComputedStyle(e.ownerDocument.documentElement).scrollPaddingTop) || 0;

/** Auswahl der Ansicht einer Seite; läuft beim Scrollen oben mit. */
@Component({
  selector: 'ks-view-tabs',
  imports: [RouterLink],
  templateUrl: './view-tabs.html',
  styleUrl: './view-tabs.scss',
})
export class ViewTabs {
  readonly views = input.required<readonly PageView[]>();
  readonly current = input.required<string>();

  private readonly start = viewChild.required<ElementRef<HTMLElement>>('start');
  private last: string | null = null;

  /** Die erste Ansicht steht nicht in der Adresse. */
  protected readonly links = computed(() => this.views().map((v, i) => ({ ...v, active: v.id === this.current(), params: { [VIEW_PARAM]: i === 0 ? null : v.id } })));

  constructor() {
    // Was man in welcher Ansicht erfährt, steht am Info-Zeichen der Überschrift.
    const page = inject(PageViews);
    effect(() => page.shown.set(this.views()));
    inject(DestroyRef).onDestroy(() => page.shown.set([]));
    // Wer weit unten umschaltet, landet am Anfang der neuen Ansicht.
    afterRenderEffect(() => {
      const [current, start] = [this.current(), this.start().nativeElement];
      if (this.last !== null && this.last !== current && start.getBoundingClientRect().top < barHeight(start)) start.scrollIntoView({ block: 'start' });
      this.last = current;
      // Auf dem Handy passen nicht alle Ansichten nebeneinander; die gewählte rückt in die Mitte.
      const nav = start.nextElementSibling as HTMLElement;
      const active = nav.querySelector<HTMLElement>(`[data-testid="view-${current}"]`);
      if (active) nav.scrollLeft = active.offsetLeft - (nav.clientWidth - active.offsetWidth) / 2;
    });
  }
}
