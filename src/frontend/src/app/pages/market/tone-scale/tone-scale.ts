import { Component, computed, input } from '@angular/core';

/** Waagerechte Skala von „ungünstig“ (links) nach „günstig“ (rechts) mit Feldern und einem Zeiger. */
@Component({
  selector: 'ks-tone-scale',
  templateUrl: './tone-scale.html',
  styleUrl: './tone-scale.scss',
})
export class ToneScale {
  /** -1 bis 1. */
  readonly position = input.required<number>();
  /** Werte an den Grenzen der Felder. */
  readonly bad = input<string | null>(null);
  readonly good = input<string | null>(null);
  /** Fünf Felder wie im Barometer der Gesamtlage, für Mittelwerte; sonst drei gleich breite. */
  readonly average = input(false);
  readonly label = input('');

  /** Der Zeiger bleibt auch am Rand ganz sichtbar. */
  protected readonly left = computed(() => 2 + ((Math.min(1, Math.max(-1, this.position())) + 1) / 2) * 96);
}
