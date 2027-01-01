import { dayNumber } from './scales';

type Values = readonly (number | null | undefined)[];

/** Eine Kerze über die Tage `from` bis vor `to`. */
export interface Bar { from: number; to: number; open: number; high: number; low: number; close: number }

/** Höchster und tiefster Kurs je Tag, als Vielfaches des Tagesschlusses; damit passt er auch zu umgerechneten Reihen. */
export interface DayRange { start: string; high: readonly (number | null)[]; low: readonly (number | null)[]; provider: string; website: string }

/** Übliche Längen einer Kerze in Tagen; alles ab einer Woche beginnt montags. */
const SIZES = [1, 7, 14, 28, 56, 91, 182, 364];
/** Der 05.01.1970 war ein Montag. */
const MONDAY = 4;

/** Kürzeste Kerze, die im Ausschnitt noch `minimum` Pixel breit ist. */
export const candleSize = (days: number, pixels: number, minimum: number): number => SIZES.find((s) => (pixels / Math.max(1, days)) * s >= minimum) ?? SIZES[SIZES.length - 1];

export const sizeName = (size: number): string => (size === 1 ? 'einen Tag' : size === 7 ? 'eine Woche' : `${size / 7} Wochen`);

/**
 * Kerzen aus Tagesschlusskursen. Jede beginnt mit dem Schluss davor. Hoch und Tief sind die höchsten und tiefsten Schlusskurse darin, mit `range` die echten Ausschläge.
 * Tage ohne neuen Kurs, etwa Wochenenden an der Börse, ergeben keine Kerze. Die Gruppen liegen fest, damit beim Verschieben nichts springt.
 */
export function candlesOf(values: Values, span: { from: number; to: number }, size: number, start: string | null, range: DayRange | null = null): Bar[] {
  const shift = size > 1 && start ? (((MONDAY - dayNumber(start)) % 7) + 7) % 7 : 0;
  const offset = range && start ? dayNumber(start) - dayNumber(range.start) : 0;
  const bars: Bar[] = [];
  const [first, end] = [Math.max(0, span.from), Math.min(span.to, values.length - 1)];
  const begin = shift + Math.floor((first - shift) / size) * size;
  let before: number | null = null;
  for (let i = begin - 1; i >= 0 && before === null; i--) before = values[i] ?? null;
  for (let from = begin; from <= end; from += size) {
    const bar: Bar = { from, to: from + size, open: before ?? NaN, high: before ?? -Infinity, low: before ?? Infinity, close: NaN };
    let moved = false;
    for (let i = Math.max(0, from); i < from + size && i < values.length; i++) {
      const v = values[i];
      if (v === null || v === undefined) continue;
      if (Number.isNaN(bar.open)) bar.open = v;
      moved ||= v !== before;
      const [high, low] = range ? [range.high[i + offset] ?? 1, range.low[i + offset] ?? 1] : [1, 1];
      bar.high = Math.max(bar.high, v * Math.max(1, high));
      bar.low = Math.min(bar.low, v * Math.min(1, low));
      bar.close = before = v;
    }
    if (moved && !Number.isNaN(bar.close)) bars.push(bar);
  }
  return bars;
}
