import { Component, DOCUMENT, effect, inject, input } from '@angular/core';
import { scrollToSection } from '../scroll-to';

/** Abschnitt einer Seite mit Überschrift und dem Satz, was man dort erfährt. Immer offen; `target`: die Adresse nennt genau ihn. `aside` steht rechts in der Überschrift. */
@Component({
  selector: 'ks-page-section',
  templateUrl: './page-section.html',
  styleUrl: './page-section.scss',
})
export class PageSection {
  readonly name = input.required<string>();
  readonly label = input.required<string>();
  readonly question = input<string>();
  readonly target = input(false);
  /** Allein auf der Seite braucht ein Abschnitt keine eigene Überschrift. */
  readonly alone = input(false);

  constructor() {
    const document = inject(DOCUMENT);
    effect(() => {
      // Erst nach dem Wechsel der Seite, der selbst an deren Anfang springt.
      if (this.target()) setTimeout(() => scrollToSection(document, `teil-${this.name()}`));
    });
  }
}
