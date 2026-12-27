/** Einstellbare Moving Averages. Reine Funktionen über Tageswerten. */

export type MaUnit = 'D' | 'W';
export type MaKind = 'SMA' | 'EMA';
export interface MaSetting { length: number; unit: MaUnit; kind: MaKind }

export const MAX_AVERAGES = 5;
export const DEFAULT_AVERAGES: readonly MaSetting[] = [{ length: 50, unit: 'D', kind: 'SMA' }, { length: 200, unit: 'D', kind: 'SMA' }, { length: 200, unit: 'W', kind: 'SMA' }];

const LIMIT: Record<MaUnit, number> = { D: 1500, W: 210 };

export const maDays = (s: MaSetting): number => s.length * (s.unit === 'W' ? 7 : 1);
/** „200-Day MA“, „21-Week EMA“; der einfache Durchschnitt heißt wie üblich nur MA. */
export const maName = (s: MaSetting): string => `${s.length}-${s.unit === 'W' ? 'Week' : 'Day'} ${s.kind === 'EMA' ? 'EMA' : 'MA'}`;
export const maValid = (s: MaSetting): boolean => Number.isInteger(s.length) && s.length >= 2 && s.length <= LIMIT[s.unit];

/** Werte je Tag; `null`, solange das Fenster nicht gefüllt ist. */
export function movingAverage(values: readonly number[], s: MaSetting): (number | null)[] {
  const days = maDays(s);
  let sum = 0;
  let ema = 0;
  return values.map((v, i) => {
    sum += v;
    if (i >= days) sum -= values[i - days];
    if (i < days - 1) return null;
    if (s.kind === 'SMA') return sum / days;
    ema = i === days - 1 ? sum / days : ema + (2 / (days + 1)) * (v - ema);
    return ema;
  });
}
