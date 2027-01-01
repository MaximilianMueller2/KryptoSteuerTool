import { Component, DOCUMENT, effect, inject, input } from '@angular/core';
import { scrollToSection } from '../scroll-to';
import { PageInfo } from '../page-info/page-info';
import { entryId } from '../sub-page';

/** Abschnitt einer Seite mit Überschrift und dem Satz, was man dort erfährt. Immer offen; `target`: die Adresse nennt genau ihn. `aside` steht rechts in der Überschrift. */
@Component({
  selector: 'ks-page-section',
  imports: [PageInfo],
  templateUrl: './page-section.html',
  styleUrl: './page-section.scss',
})
export class PageSection {
  readonly name = input.required<string>();
  readonly label = input.required<string>();
  readonly question = input<string>();
  readonly target = input(false);
  /** Eintrag dieses Abschnitts, zu dem es genau geht. */
  readonly entry = input<string | null>(null);
  /** Allein auf der Seite braucht ein Abschnitt keine eigene Überschrift. */
  readonly alone = input(false);

  constructor() {
    const document = inject(DOCUMENT);
    effect(() => {
      // Erst nach dem Wechsel der Seite, der selbst an deren Anfang springt.
      const entry = this.entry();
      if (this.target() || entry) setTimeout(() => scrollToSection(document, ...(entry ? [entryId(entry)] : []), `teil-${this.name()}`));
    });
  }
}
