import { CashFlowMonth } from '../../../core/api/wealth-api';
import { BarSeries } from '../../../core/charts/period-bars/period-bars';

export type FlowKey = Exclude<keyof CashFlowMonth, 'month'>;
export type FlowTopicId = 'budget' | 'earnings' | 'deposits' | 'costs';
export interface FlowSeries extends BarSeries { key: FlowKey; /** Geld geht ab: Säule nach unten. */ out?: boolean }
export interface FlowTopic { id: FlowTopicId; label: string; series: FlowSeries[]; /** Wort für die Summe aller Reihen. */ sum: string }

/** Jede Art behält ihre Farbe, egal was sonst zu sehen ist. */
export const FLOW_TOPICS: FlowTopic[] = [
  { id: 'budget', label: 'Einnahmen und Ausgaben', sum: 'Übrig', series: [{ key: 'income', name: 'Einnahmen', color: 'var(--ks-c1)' }, { key: 'spending', name: 'Ausgaben', color: 'var(--ks-c2)', out: true }] },
  { id: 'earnings', label: 'Erträge', sum: 'Zusammen', series: [{ key: 'dividends', name: 'Dividenden', color: 'var(--ks-c1)' }, { key: 'interest', name: 'Zinsen', color: 'var(--ks-c3)' }, { key: 'rewards', name: 'Staking und Boni', color: 'var(--ks-c5)' }] },
  { id: 'deposits', label: 'Eingezahlt', sum: 'Unterm Strich', series: [{ key: 'paidIn', name: 'Eingezahlt', color: 'var(--ks-c1)' }, { key: 'paidOut', name: 'Ausgezahlt', color: 'var(--ks-c2)', out: true }] },
  { id: 'costs', label: 'Gebühren und Steuern', sum: 'Zusammen', series: [{ key: 'fees', name: 'Gebühren', color: 'var(--ks-c2)' }, { key: 'taxes', name: 'Einbehaltene Steuern', color: 'var(--ks-c4)' }] },
];

const signed = (s: FlowSeries, m: CashFlowMonth): number => (s.out ? -m[s.key] || 0 : m[s.key]);
/** Unter einem halben Cent ist nichts. */
const some = (v: number): boolean => Math.abs(v) >= 0.005;

/** Nur Themen, zu denen es etwas gibt, und darin nur Reihen mit Werten. */
export const topicsOf = (months: CashFlowMonth[]): FlowTopic[] =>
  FLOW_TOPICS.map((t) => ({ ...t, series: t.series.filter((s) => months.some((m) => some(m[s.key]))) })).filter((t) => t.series.length > 0);

/** Ein Monat (`2026-12`) oder ein Jahr (`2026`) mit den Werten der Reihen, Abgänge negativ. */
export interface FlowPeriod { key: string; values: number[] }

export function periodsOf(months: CashFlowMonth[], topic: FlowTopic, by: 'month' | 'year'): FlowPeriod[] {
  const sums = new Map<string, number[]>();
  for (const m of months) {
    const key = m.month.slice(0, by === 'year' ? 4 : 7);
    const before = sums.get(key);
    sums.set(key, topic.series.map((s, i) => (before?.[i] ?? 0) + signed(s, m)));
  }
  return [...sums].map(([key, values]) => ({ key, values }));
}

/** Ob Bankumsätze den Zeitraum ganz abdecken; an den ersten Tagen eines Monats darf noch nichts gebucht sein. */
export const isCovered = (key: string, bankSince: string | null): boolean => bankSince !== null && `${key.length === 4 ? `${key}-01` : key}-05` >= bankSince;

/** Zwölf Monate bis `end` (oder dem neuesten); gibt es `end` nicht mehr, gelten die neuesten. */
export function windowOf(all: FlowPeriod[], end: string | null, size = 12): { shown: FlowPeriod[]; older: string | null; newer: string | null } {
  const found = all.findIndex((p) => p.key === end);
  const last = found < 0 ? all.length - 1 : Math.max(found, Math.min(size, all.length) - 1);
  return {
    shown: all.slice(Math.max(0, last - size + 1), last + 1),
    older: last - size >= 0 ? all[Math.max(last - size, Math.min(size, all.length) - 1)].key : null,
    newer: last < all.length - 1 ? all[Math.min(all.length - 1, last + size)].key : null,
  };
}
