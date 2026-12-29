import { Component, computed, input } from '@angular/core';

const R = 92;
const CENTER = { x: 130, y: 116 };

/** Punkt auf dem Halbkreis; `t` von 0 (links) bis 1 (rechts). */
const at = (t: number, radius: number): { x: number; y: number } => {
  const angle = Math.PI * (1 - t);
  return { x: +(CENTER.x + Math.cos(angle) * radius).toFixed(1), y: +(CENTER.y - Math.sin(angle) * radius).toFixed(1) };
};
const arc = (from: number, to: number): string => `M${at(from, R).x} ${at(from, R).y}A${R} ${R} 0 0 1 ${at(to, R).x} ${at(to, R).y}`;

/** `to`: Ende der Stufe, von 0 (links) bis 1 (rechts). */
export interface DialZone { color: string; to: number }
export interface DialTick { at: number; text: string }

/** Tacho mit farbigen Stufen. Was der Zeiger bedeutet, steht immer auch als Wort daneben. */
@Component({ selector: 'ks-dial', templateUrl: './dial.html', styleUrl: './dial.scss' })
export class Dial {
  readonly zones = input.required<DialZone[]>();
  readonly ticks = input<DialTick[]>([]);
  readonly position = input.required<number>();
  readonly label = input.required<string>();

  protected readonly center = CENTER;
  protected readonly arcs = computed(() => this.zones().map((z, i, all) => ({ color: z.color, path: arc((i ? all[i - 1].to : 0) + 0.006, z.to - 0.006) })));
  protected readonly marks = computed(() => this.ticks().map((t) => ({ ...at(t.at, R + 22 + 5 * Math.abs(Math.cos(Math.PI * t.at))), text: t.text })));
  protected readonly needle = computed(() => at(Math.max(0, Math.min(1, this.position())), R - 20));
}
