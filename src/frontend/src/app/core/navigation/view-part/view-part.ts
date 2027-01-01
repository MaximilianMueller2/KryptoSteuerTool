import { Component, DOCUMENT, computed, effect, inject, input, linkedSignal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ShownPart } from '../current-view';
import { PageInfo } from '../page-info/page-info';
import { scrollToSection } from '../scroll-to';

/** Teil einer Ansicht: Überschrift und Frage bleiben sichtbar, der Inhalt steht offen oder klappt auf. Die Seite fragt `open`, damit Zugeklapptes nichts lädt. `aside` steht rechts in der Überschrift. */
@Component({
  selector: 'ks-view-part',
  imports: [MatIconModule, PageInfo],
  templateUrl: './view-part.html',
  styleUrl: './view-part.scss',
  host: { '[class.framed]': 'part().framed', '[class.fixed]': 'part().fixed' },
})
export class ViewPart {
  readonly part = input.required<ShownPart>();

  // Nur eine neue Vorgabe zählt; frische Daten klappen nichts wieder zu.
  private readonly preset = computed(() => this.part().open);
  private readonly target = computed(() => (this.part().target ? this.part().id : null));
  readonly open = linkedSignal(() => this.preset());

  constructor() {
    const document = inject(DOCUMENT);
    effect(() => {
      const id = this.target();
      // Erst nach dem Wechsel der Ansicht, der selbst an deren Anfang springt.
      if (id) setTimeout(() => scrollToSection(document, `teil-${id}`));
    });
  }
}
