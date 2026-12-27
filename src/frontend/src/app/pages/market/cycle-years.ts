/** Vierjahreszyklus nach Kalenderjahren. Reine Funktionen. */

export type YearPhase = 'bear' | 'turn' | 'bull';
export const PHASES: Record<YearPhase, { name: string; color: string }> = {
  bear: { name: 'Bärenmarkt', color: 'var(--ks-low)' },
  turn: { name: 'Übergang', color: 'var(--ks-mid)' },
  bull: { name: 'Bullenmarkt', color: 'var(--ks-high)' },
};

/** 2018, 2022, 2026 … waren Bärenmärkte, das Jahr danach der Übergang, die beiden folgenden Bullenmärkte. */
export const phaseOf = (year: number): YearPhase => (year % 4 === 2 ? 'bear' : year % 4 === 3 ? 'turn' : 'bull');

export interface YearRange { year: number; phase: YearPhase; low: number; high: number }

/** Tiefster und höchster Wert je Kalenderjahr; `day` liefert den Tag zu einer Stelle. */
export function yearRanges(count: number, day: (index: number) => string, low: (index: number) => number, high: (index: number) => number): YearRange[] {
  const years = new Map<number, YearRange>();
  for (let i = 0; i < count; i++) {
    const year = Number(day(i).slice(0, 4));
    const known = years.get(year);
    if (known) [known.low, known.high] = [Math.min(known.low, low(i)), Math.max(known.high, high(i))];
    else years.set(year, { year, phase: phaseOf(year), low: low(i), high: high(i) });
  }
  return [...years.values()];
}
