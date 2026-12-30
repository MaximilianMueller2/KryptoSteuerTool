import { Component, computed, input } from '@angular/core';
import { MarketWords } from '../../../core/navigation/market-words/market-words';
import { verdict } from '../market-readings';

const R = 84;
const CENTER = { x: 110, y: 104 };

/** Punkt auf dem Halbkreis; `t` von 0 (links) bis 1 (rechts). */
const at = (t: number, radius: number): string => {
  const angle = Math.PI * (1 - t);
  return `${(CENTER.x + Math.cos(angle) * radius).toFixed(1)} ${(CENTER.y - Math.sin(angle) * radius).toFixed(1)}`;
};
const arc = (from: number, to: number): string => `M${at(from, R)}A${R} ${R} 0 0 1 ${at(to, R)}`;

/** Barometer der gesamten Lage: Halbkreis mit fünf Feldern und Zeiger. */
@Component({
  selector: 'ks-market-dial',
  imports: [MarketWords],
  templateUrl: './market-dial.html',
  styleUrl: './market-dial.scss',
})
export class MarketDial {
  /** -1 (alles negativ) bis 1 (alles positiv). */
  readonly score = input.required<number>();
  /** Wovon die Lage gezeigt wird, für Vorleseprogramme. */
  readonly name = input.required<string>();

  protected readonly center = CENTER;
  protected readonly verdict = computed(() => verdict(this.score()));
  /** Die Grenzen entsprechen den Worten in `verdict`. */
  protected readonly zones = [[0, 0.25, 'z0'], [0.25, 0.425, 'z1'], [0.425, 0.575, 'z2'], [0.575, 0.75, 'z3'], [0.75, 1, 'z4']].map(([from, to, name]) => ({ name, path: arc(Number(from) + 0.006, Number(to) - 0.006) }));
  protected readonly needle = computed(() => at((Math.min(1, Math.max(-1, this.score())) + 1) / 2, R - 18));
}
