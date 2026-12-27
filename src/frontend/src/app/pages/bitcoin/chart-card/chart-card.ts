import { Component, computed, input, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { CycleOverlay, Overlay } from '../../../core/charts/cycle-overlay/cycle-overlay';
import { cycleLines } from '../../../core/charts/cycles';

/** Rahmen eines Schaubilds: Titel, Lage in einem Satz, Schaubild, Erklärung zum Aufklappen und Quelle. Mit `overlay` lassen sich die Zyklen übereinanderlegen. */
@Component({
  selector: 'ks-chart-card',
  imports: [CycleOverlay, MatButtonToggleModule],
  templateUrl: './chart-card.html',
  styleUrl: './chart-card.scss',
})
export class ChartCard {
  readonly heading = input.required<string>();
  /** Was das Schaubild gerade sagt. */
  readonly reading = input('');
  /** Weitere Zahlen dazu; stehen aufklappbar vor der Erklärung. */
  readonly detail = input('');
  /** Wie man es liest. */
  readonly help = input.required<string>();
  /** Ohne eigene Fläche, wenn das Schaubild schon in einer Karte steht. */
  readonly plain = input(false);
  readonly source = input<{ provider: string; website: string } | undefined>();
  readonly overlay = input<Overlay | null>(null);

  protected readonly mode = signal<'time' | 'cycles'>('time');
  /** Nur sinnvoll, wenn es Werte aus mindestens zwei Zyklen gibt. */
  protected readonly comparable = computed(() => {
    const o = this.overlay();
    return !!o && cycleLines(o.values, o.start, o.marks, 'halving').length > 1;
  });
}
