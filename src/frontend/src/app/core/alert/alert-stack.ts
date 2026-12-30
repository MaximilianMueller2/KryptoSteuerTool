import { DOCUMENT, Injectable, computed, inject, signal } from '@angular/core';
import { zoomOf } from '../screen-zoom';

/** Abstand zwischen zwei Meldungen und zur Kopfzeile. */
const GAP = 8;

/** Ordnet die Meldungen am oberen Rand: Jede neue steht unter den vorhandenen, und schließt sich eine, rücken die anderen nach. */
@Injectable({ providedIn: 'root' })
export class AlertStack {
  private readonly document = inject(DOCUMENT);
  private readonly entries = signal<{ readonly id: object; readonly height: number }[]>([]);
  /** Unterkante der Kopfzeile. Auf dem Handy ist sie ganz oben höher als beim Scrollen. */
  readonly top = signal(0);
  private readonly shifts = computed(() => {
    let sum = 0;
    return new Map(this.entries().map((e) => { const at = sum; sum += e.height + GAP; return [e.id, at]; }));
  });
  private readonly follow = () => this.measure();

  shiftOf(id: object): number {
    return this.shifts().get(id) ?? 0;
  }

  set(id: object, height: number): void {
    const known = this.entries().find((e) => e.id === id);
    if (known?.height === height) return;
    if (!this.entries().length) {
      this.measure();
      this.document.defaultView?.addEventListener('scroll', this.follow, { passive: true });
    }
    this.entries.update((all) => (known ? all.map((e) => (e.id === id ? { id, height } : e)) : [...all, { id, height }]));
  }

  remove(id: object): void {
    this.entries.update((all) => all.filter((e) => e.id !== id));
    if (!this.entries().length) this.document.defaultView?.removeEventListener('scroll', this.follow);
  }

  private measure(): void {
    const bar = this.document.querySelector<HTMLElement>('ks-root mat-toolbar');
    this.top.set((bar ? Math.max(0, bar.getBoundingClientRect().bottom) / zoomOf(bar) : 0) + GAP);
  }
}
