import { Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, untracked, viewChild } from '@angular/core';

/**
 * Der eine Rahmen für alles, was Schritt für Schritt geht: Konto verbinden, Steuererklärung, Zugänge einrichten. Oben der Fortschritt, dann
 * eine Überschrift, ein Satz, der Inhalt und unten die Knöpfe (`stepNav`), immer in derselben Reihenfolge: Zurück links, Weiter rechts.
 * So weiß man nach dem ersten Mal, wie es beim zweiten geht (docs/35-design.md).
 */
@Component({
  selector: 'ks-step-frame',
  templateUrl: './step-frame.html',
  styleUrl: './step-frame.scss',
})
export class StepFrame {
  readonly heading = input.required<string>();
  readonly lead = input('');
  /** Kennung des Schritts: Wechselt sie, beginnt der Blick wieder oben bei der neuen Überschrift. */
  readonly key = input.required<string>();
  /** Nummer dieses Schritts und Anzahl; ohne beides und ohne `percent` fehlt der Fortschritt, etwa beim Ansehen einer Verbindung. */
  readonly step = input(0);
  readonly steps = input(0);
  /** Eigener Fortschritt, wenn sich die Zahl der Schritte erst unterwegs ergibt. */
  readonly percent = input<number | null>(null);
  readonly chapter = input('');
  readonly note = input('');
  /** Gleich beim Erscheinen zur Überschrift springen, weil der Rahmen einen anderen ablöst. */
  readonly follows = input(false);

  private readonly title = viewChild.required<ElementRef<HTMLElement>>('title');
  private readonly top = viewChild.required<ElementRef<HTMLElement>>('top');

  protected readonly done = computed(() => this.percent() ?? (this.steps() ? Math.round((this.step() / this.steps()) * 100) : null));
  protected readonly noteText = computed(() => this.note() || (this.steps() ? `Schritt ${this.step()} von ${this.steps()}` : ''));

  constructor() {
    const injector = inject(Injector);
    let before: string | null = null;
    effect(() => {
      const key = this.key();
      const moved = before === null ? untracked(this.follows) : before !== key;
      before = key;
      // Vorlesen und Tastatur beginnen bei der neuen Überschrift statt beim Knopf der alten; auf dem Handy steht man nach „Weiter“ sonst unten.
      if (moved) afterNextRender(() => {
        this.title().nativeElement.focus({ preventScroll: true });
        this.top().nativeElement.scrollIntoView?.({ block: 'nearest' });
      }, { injector });
    });
  }
}
