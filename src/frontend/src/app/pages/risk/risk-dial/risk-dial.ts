import { Component, computed, input } from '@angular/core';
import { RiskLevel } from '../../../core/api/risk-api';
import { LEVELS, dialPosition, levelOf, percent } from '../risk-readings';

const R = 92;
const CENTER = { x: 130, y: 116 };

/** Punkt auf dem Halbkreis; `t` von 0 (links) bis 1 (rechts). */
const at = (t: number, radius: number): { x: number; y: number } => {
  const angle = Math.PI * (1 - t);
  return { x: +(CENTER.x + Math.cos(angle) * radius).toFixed(1), y: +(CENTER.y - Math.sin(angle) * radius).toFixed(1) };
};
const arc = (from: number, to: number): string => `M${at(from, R).x} ${at(from, R).y}A${R} ${R} 0 0 1 ${at(to, R).x} ${at(to, R).y}`;

/** Tacho für die Chance eines Absturzes: vier Stufen, an den Grenzen steht, welcher Chance sie entsprechen. */
@Component({ selector: 'ks-risk-dial', templateUrl: './risk-dial.html', styleUrl: './risk-dial.scss' })
export class RiskDial {
  readonly chance = input.required<number>();
  /** Übliche Chance; sie bestimmt die Stufen. */
  readonly usual = input.required<number>();
  readonly level = input.required<RiskLevel>();

  protected readonly center = CENTER;
  protected readonly zones = LEVELS.map((l, i) => ({ css: l.css, path: arc(i / LEVELS.length + 0.006, (i + 1) / LEVELS.length - 0.006) }));
  protected readonly ticks = computed(() => LEVELS.slice(1).map((l, i) => ({ ...at((i + 1) / LEVELS.length, R + 22), text: percent(l.from * this.usual()) })));
  protected readonly needle = computed(() => at(dialPosition(this.chance(), this.usual()), R - 20));
  protected readonly word = computed(() => levelOf(this.level()));
  protected readonly value = computed(() => percent(this.chance()));
}
