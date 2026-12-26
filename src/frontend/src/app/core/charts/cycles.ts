import { ChartLine } from './time-chart/time-chart';
import { daysBetween } from './scales';

/** Startpunkt, an dem die Zyklen übereinandergelegt werden. */
export type Anchor = 'low' | 'halving' | 'top';

export interface CycleMarks { extremes: { day: string; isTop: boolean }[]; halvings: string[] }

/** Kräftig nur der laufende Zyklus; die drei davor behalten ihre Farbe. */
export const CYCLE_COLORS = ['var(--ks-price)', 'var(--ks-c1)', 'var(--ks-c2)', 'var(--ks-c3)'];

export interface CycleLine extends ChartLine { day: string }

/** Startpunkte der letzten vier Zyklen, neueste zuerst. */
export function cycleStarts(marks: CycleMarks, anchor: Anchor): string[] {
  const days = anchor === 'halving' ? marks.halvings : marks.extremes.filter((e) => e.isTop === (anchor === 'top')).map((e) => e.day);
  return days.slice(-CYCLE_COLORS.length).reverse();
}

/**
 * Zerlegt eine Tagesreihe in Zyklen, die alle bei Tag 0 beginnen. Mit `relative` zählt das Vielfache des Startwerts. Zyklen ohne Werte entfallen,
 * die übrigen behalten ihre Farbe.
 */
export function cycleLines(values: readonly (number | null)[], start: string, marks: CycleMarks, anchor: Anchor, relative = false): CycleLine[] {
  const starts = cycleStarts(marks, anchor);
  return starts.flatMap((day, i) => {
    const from = daysBetween(start, day);
    const until = i === 0 ? values.length : Math.min(values.length, daysBetween(start, starts[i - 1]));
    const part = Array.from({ length: Math.max(0, until - from) }, (_, d) => values[from + d] ?? null);
    const base = part[0];
    const shown = relative ? (base ? part.map((v) => (v === null ? null : v / base)) : []) : part;
    if (!shown.some((v) => v !== null)) return [];
    return [{ day, name: `${i === 0 ? 'seit' : 'ab'} ${day.slice(0, 4)}`, color: CYCLE_COLORS[i], width: i === 0 ? 3 : 1.75, values: shown }];
  });
}

/** Gleitender Durchschnitt der letzten `days` Tage; Lücken zählen nicht mit. */
export function smooth(values: readonly (number | null)[], days: number): (number | null)[] {
  let sum = 0;
  let count = 0;
  return values.map((v, i) => {
    const old = i >= days ? values[i - days] : null;
    if (v !== null) [sum, count] = [sum + v, count + 1];
    if (old !== null) [sum, count] = [sum - old, count - 1];
    return v === null || count === 0 ? null : sum / count;
  });
}
