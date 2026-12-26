import { Component, computed, input, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { Anchor, CycleMarks, cycleLines } from '../cycles';
import { formatDay, formatNumber } from '../scales';
import { ChartGuide, TimeChart } from '../time-chart/time-chart';

/** Eine Tagesreihe, deren Zyklen sich übereinanderlegen lassen. */
export interface Overlay {
  /** Was die Linien zeigen, z. B. „Abstand zum 200-Tage-Schnitt“. */
  name: string;
  values: readonly (number | null)[];
  start: string;
  marks: CycleMarks;
  format: (v: number) => string;
  axis?: (v: number) => string;
  guides?: ChartGuide[];
  domain?: [number, number];
  log?: boolean;
  /** Vielfaches des Startwerts statt des Werts selbst. */
  relative?: boolean;
}

const WORD: Record<Anchor, string> = { low: 'Tief', halving: 'Halving', top: 'Hoch' };

/** Legt die letzten vier Zyklen übereinander, wahlweise ab Tief, Halving oder Hoch, und nennt je Zyklus den Wert am selben Tag. */
@Component({
  selector: 'ks-cycle-overlay',
  imports: [MatButtonToggleModule, TimeChart],
  templateUrl: './cycle-overlay.html',
  styleUrl: './cycle-overlay.scss',
})
export class CycleOverlay {
  readonly overlay = input.required<Overlay>();
  readonly height = input(320);
  protected readonly anchor = signal<Anchor>('halving');

  protected readonly lines = computed(() => {
    const o = this.overlay();
    return cycleLines(o.values, o.start, o.marks, this.anchor(), o.relative);
  });
  /** Heutiger Tag im laufenden Zyklus. */
  protected readonly now = computed(() => (this.lines()[0]?.values.length ?? 1) - 1);
  protected readonly events = computed(() => [{ index: this.now(), label: 'heute' }]);
  protected readonly reading = computed(() => {
    const lines = this.lines();
    const day = `Heute ist Tag ${formatNumber(this.now())} seit dem ${WORD[this.anchor()]} am ${formatDay(lines[0].day)}.`;
    return lines.length > 1 ? `${day} Neben jedem Zyklus steht sein Wert am selben Tag.` : day;
  });
}
