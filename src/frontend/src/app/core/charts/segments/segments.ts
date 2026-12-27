import { Component, computed, input } from '@angular/core';

/** „3 von 5“ als Kästchen: gefüllte zählen, leere fehlen. Ab `needed` gilt es, bis dahin sind sie zurückhaltend gefärbt. */
@Component({ selector: 'ks-segments', templateUrl: './segments.html', styleUrl: './segments.scss' })
export class Segments {
  readonly on = input.required<number>();
  readonly all = input.required<number>();
  readonly needed = input(1);
  readonly color = input('var(--ks-c1)');

  protected readonly parts = computed(() => Array.from({ length: this.all() }, (_, i) => i < this.on()));
}
