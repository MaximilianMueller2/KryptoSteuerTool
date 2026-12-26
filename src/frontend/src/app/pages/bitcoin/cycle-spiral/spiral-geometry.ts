import { BitcoinView, DateRange } from '../../../core/api/bitcoin-api';
import { addDays, dayNumber } from '../../../core/charts/scales';
import { lastIndex } from '../bitcoin-readings';

/** Geometrie der Zyklus-Spirale: eine Umdrehung im Uhrzeigersinn = vier Jahre, oben beginnt 2009 (2013, 2017, …), außen = höherer Kurs (logarithmisch). */

export const SIZE = 1000;
const CENTER = SIZE / 2;
/** Rand ohne Inhalt, der nicht gezeichnet wird. */
export const MARGIN = 88;
const CYCLE_DAYS = 1461;
const ZERO = dayNumber('2009-01-01');
/** Radius des äußeren Rings der Zeichenfläche. */
export const OUTER = 372;
/** Kleinster dargestellter Kurs als Zehnerpotenz. */
const LOW_EXP = -1.6;
export const COLORS = 9;

export interface Point { x: number; y: number }
export interface SpiralPoint extends Point { index: number }

export const angleOf = (day: number): number => ((day - ZERO) / CYCLE_DAYS) * 2 * Math.PI;

export function polar(angle: number, radius: number): Point {
  return { x: CENTER + radius * Math.sin(angle), y: CENTER - radius * Math.cos(angle) };
}

export class SpiralGeometry {
  private readonly first: number;
  private readonly highExp: number;

  constructor(private readonly view: BitcoinView) {
    this.first = dayNumber(view.start!);
    this.highExp = Math.log10(view.closes.reduce((a, b) => Math.max(a, b), 1)) + 0.25;
  }

  radius(price: number): number {
    return Math.max(0, ((Math.log10(price) - LOW_EXP) / (this.highExp - LOW_EXP)) * OUTER);
  }

  at(index: number): SpiralPoint {
    return { index, ...polar(angleOf(this.first + index), this.radius(this.view.closes[index])) };
  }

  onDay(day: string, price: number): Point {
    return polar(angleOf(dayNumber(day)), this.radius(price));
  }

  /** Heutiger Punkt beim laufenden Kurs. */
  today(price: number): Point {
    return polar(angleOf(this.first + lastIndex(this.view)), this.radius(price));
  }

  /** Jede Umdrehung einzeln, die älteste zuerst. */
  turns(): { from: number; to: number; current: boolean; segments: { color: number | null; path: string }[] }[] {
    const end = lastIndex(this.view);
    const turns = [];
    for (let year = 2009; ; year += 4) {
      const start = dayNumber(`${year}-01-01`) - this.first;
      const next = dayNumber(`${year + 4}-01-01`) - this.first;
      if (start > end) return turns;
      if (next > 0) turns.push({ from: year, to: year + 3, current: next > end, segments: this.segments(Math.max(0, start), Math.min(end, next)) });
    }
  }

  /** Aufeinanderfolgende Tage gleicher Farbstufe als ein Linienzug; Stufe 0 = schwach, 8 = stark, `null` = noch keine Einstufung. */
  segments(from = 0, end = lastIndex(this.view)): { color: number | null; path: string }[] {
    const result: { color: number | null; path: string }[] = [];
    const strength = this.view.lines.strength;
    let color: number | null | undefined;
    // Jeder dritte Tag genügt fürs Auge; der letzte ist immer dabei.
    for (let i = from; i <= end; i = i < end ? Math.min(i + 3, end) : end + 1) {
      const s = strength[i];
      const next = s === null || s === undefined ? null : Math.min(COLORS - 1, Math.floor(((s + 2) / 4) * COLORS));
      const p = this.at(i);
      const point = `${p.x.toFixed(1)},${p.y.toFixed(1)}`;
      if (result.length) result[result.length - 1].path += `L${point}`;
      if (next !== color) result.push({ color: next, path: `M${point}` });
      color = next;
    }
    return result;
  }

  rings(): { radius: number; exp: number }[] {
    const rings = [];
    for (let e = Math.ceil(LOW_EXP); e <= this.highExp; e++) rings.push({ radius: this.radius(10 ** e), exp: e });
    return rings;
  }

  /** Tortenstück eines Zeitfensters (kürzer als ein halber Zyklus). */
  static sector(range: DateRange): string {
    const from = polar(angleOf(dayNumber(range.from)), OUTER);
    const to = polar(angleOf(dayNumber(range.to)), OUTER);
    return `M${CENTER},${CENTER}L${from.x},${from.y}A${OUTER},${OUTER} 0 0 1 ${to.x},${to.y}Z`;
  }

  /** Nächster Tag der Linie zu einem Punkt der Zeichenfläche; `null`, wenn keiner in der Nähe liegt. */
  nearest(x: number, y: number): SpiralPoint | null {
    let best: SpiralPoint | null = null;
    let distance = 35 ** 2;
    for (let i = 0; i < this.view.closes.length; i++) {
      const p = this.at(i);
      const d = (p.x - x) ** 2 + (p.y - y) ** 2;
      if (d < distance) {
        distance = d;
        best = p;
      }
    }
    return best;
  }

  dayOf(index: number): string {
    return addDays(this.view.start!, index);
  }
}

/** Bogen für Text am Rand; in der unteren Hälfte läuft er andersherum, damit die Schrift nicht auf dem Kopf steht. */
export function labelArc(middle: number, radius: number, span: number): string {
  const flip = Math.cos(middle) < -0.01;
  const [a, b] = flip ? [middle + span / 2, middle - span / 2] : [middle - span / 2, middle + span / 2];
  const r = flip ? radius + 18 : radius;
  const [from, to] = [polar(a, r), polar(b, r)];
  return `M${from.x.toFixed(1)},${from.y.toFixed(1)}A${r},${r} 0 0 ${flip ? 0 : 1} ${to.x.toFixed(1)},${to.y.toFixed(1)}`;
}
