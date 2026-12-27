import { MonthReturn } from '../../core/api/market-api';

/** Jahre nach ihrer Stelle im US-Wahlzyklus. */
export type YearFilter = 'all' | 'midterm' | 'preElection' | 'election' | 'postElection';
const REST: Record<Exclude<YearFilter, 'all'>, number> = { election: 0, postElection: 1, midterm: 2, preElection: 3 };

export interface MonthCell { change: number; running: boolean }
export interface YearRow { year: number; months: (MonthCell | null)[]; total: number; running: boolean }
export interface MonthStat { mean: number; deviation: number | null; up: number; count: number }

export const yearMatches = (year: number, filter: YearFilter): boolean => filter === 'all' || year % 4 === REST[filter];

/** Eine Zeile je Jahr, neueste zuerst; `total` ist die Veränderung über die vorhandenen Monate. */
export function yearRows(months: readonly MonthReturn[], filter: YearFilter): YearRow[] {
  const rows = new Map<number, YearRow>();
  for (const m of months) {
    if (!yearMatches(m.year, filter)) continue;
    const row = rows.get(m.year) ?? { year: m.year, months: Array(12).fill(null), total: 0, running: false };
    row.months[m.month - 1] = { change: m.change, running: m.running };
    row.total = (1 + row.total) * (1 + m.change) - 1;
    row.running ||= m.running;
    rows.set(m.year, row);
  }
  return [...rows.values()].sort((a, b) => b.year - a.year);
}

/** Durchschnitt, Standardabweichung und Zahl der Gewinne je Monat; der laufende Monat zählt noch nicht mit. */
export function monthStats(rows: readonly YearRow[]): (MonthStat | null)[] {
  return Array.from({ length: 12 }, (_, i) => stat(rows.flatMap((r) => (r.months[i] && !r.months[i]!.running ? [r.months[i]!.change] : []))));
}

/** Dasselbe für ganze Jahre; angebrochene zählen nicht mit. */
export const yearStats = (rows: readonly YearRow[]): MonthStat | null => stat(rows.filter((r) => !r.running && r.months.every((m) => m)).map((r) => r.total));

function stat(values: number[]): MonthStat | null {
  if (values.length === 0) return null;
  const mean = values.reduce((a, b) => a + b, 0) / values.length;
  const deviation = values.length > 1 ? Math.sqrt(values.reduce((a, b) => a + (b - mean) ** 2, 0) / (values.length - 1)) : null;
  return { mean, deviation, up: values.filter((v) => v > 0).length, count: values.length };
}
