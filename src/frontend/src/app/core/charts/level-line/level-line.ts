import { Component, computed, input } from '@angular/core';

const LETTER = 7;
const GAP = 10;

/** Schild mit dem Betrag am Mauszeiger: waagerecht neben dem Zeiger, auf der Seite, auf der das Hinweisfeld nicht steht. */
export function levelTag(x: number, text: string, flip: boolean, width: number): { left: number; width: number; tight: boolean } {
  const own = text.length * LETTER + 16;
  const left = flip ? x + GAP : x - GAP - own;
  // Am rechten Rand rückt das Schild auf die andere Seite; das Hinweisfeld weicht dann nach unten aus.
  const tight = flip && left + own > width;
  return { left: tight ? x - GAP - own : Math.max(0, left), width: own, tight };
}

/** Waagerechte Linie auf Höhe des Mauszeigers mit dem Betrag, den diese Höhe bedeutet. */
@Component({
  selector: 'ks-level-line',
  templateUrl: './level-line.html',
  styleUrl: './level-line.scss',
})
export class LevelLine {
  readonly level = input.required<{ x: number; y: number; text: string; flip: boolean }>();
  readonly from = input.required<number>();
  readonly to = input.required<number>();
  readonly width = input.required<number>();

  protected readonly tag = computed(() => levelTag(this.level().x, this.level().text, this.level().flip, this.width()));
}
