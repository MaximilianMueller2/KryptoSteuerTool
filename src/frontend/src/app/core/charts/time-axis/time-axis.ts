import { Component, input } from '@angular/core';
import { TimeAxis } from './time-scale';

/** Platz unter dem Schaubild für eine und für zwei Zeilen. */
export const axisHeight = (axis: TimeAxis): number => (axis.periods.length > 0 ? 42 : 26);

/** Zeichnet die Zeitachse eines Schaubilds: Striche, feine Einheit, darunter die grobe, und Linien am Wechsel. */
// In einem SVG sind nur SVG-Elemente erlaubt, deshalb hängt die Komponente an einem <g>.
// eslint-disable-next-line @angular-eslint/component-selector
@Component({ selector: 'svg:g[ksTimeAxis]', templateUrl: './time-axis.html', styleUrl: './time-axis.scss' })
export class TimeAxisView {
  readonly shown = input.required<TimeAxis>({ alias: 'ksTimeAxis' });
  readonly left = input.required<number>();
  readonly top = input.required<number>();
  readonly bottom = input.required<number>();
}
