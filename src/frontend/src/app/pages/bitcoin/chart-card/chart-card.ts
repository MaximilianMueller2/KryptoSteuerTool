import { Component, input } from '@angular/core';

/** Rahmen eines Schaubilds: Titel, Lage in einem Satz, Schaubild, Erklärung zum Aufklappen und Quelle. */
@Component({
  selector: 'ks-chart-card',
  templateUrl: './chart-card.html',
  styleUrl: './chart-card.scss',
})
export class ChartCard {
  readonly heading = input.required<string>();
  /** Was das Schaubild gerade sagt. */
  readonly reading = input('');
  /** Wie man es liest. */
  readonly help = input.required<string>();
  /** Ohne eigene Fläche, wenn das Schaubild schon in einer Karte steht. */
  readonly plain = input(false);
  readonly source = input<{ provider: string; website: string } | undefined>();
}
