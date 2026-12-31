import { SavingForecast, SavingView } from '../../../core/api/finance-api';
import { BarGroup } from '../../../core/charts/group-bars/group-bars';
import { euros, monthOf, noticeable } from '../budget/budget-view';
import { percentOf } from '../saving-rate/saving-view';

/** Reihen im Schaubild, in fester Reihenfolge. */
export const SERIES = [{ name: 'Gemessen', color: 'var(--mat-sys-outline)' }, { name: 'Vorher', color: 'var(--ks-c1)' }, { name: 'Nach Optimierungen', color: 'var(--after)' }];
const [MEASURED, BEFORE, AFTER] = [0, 1, 2];
export type Ahead = 6 | 12;
/** So viele gemessene Monate stehen davor; bei zwölf voraus weniger, damit es aufs Handy passt. */
const BACK: Record<Ahead, number> = { 6: 5, 12: 3 };

const short = new Intl.DateTimeFormat('de-DE', { month: 'short', timeZone: 'UTC' });
const labelOf = (month: string): string => short.format(new Date(`${month}T00:00:00Z`)).slice(0, 3);

export interface ForecastTotal { before: number; after: number; /** Übrig in zwölf Monaten, in Euro. */ left: number; leftAfter: number }

/** Alle zwölf Monate zusammen: Ein einzelner sagt wenig, weil Jahresbeiträge in einem Monat fällig werden. @param more im Monat zusätzlich übrig. */
export function totalOf(f: SavingForecast, more: number): ForecastTotal {
  const [income, left] = [f.months.reduce((s, m) => s + m.income, 0), f.months.reduce((s, m) => s + m.left, 0)];
  const leftAfter = left + more * f.months.length;
  return { before: left / income, after: leftAfter / income, left, leftAfter };
}

/** Sparziel als Anteil; ein fester Betrag gemessen am vorausgeschätzten Einkommen. */
export function agreedOf(f: SavingForecast, saving: SavingView | null): number | null {
  if (!saving) return null;
  return saving.percent !== null ? saving.percent / 100 : saving.eur !== null ? saving.eur / f.months[0].income : null;
}

export interface ForecastGroup extends BarGroup { title: string; facts: string[] }

/** Gemessene Monate, der laufende bis zu seinem Ende gedacht, dann die Vorausschau. */
export function groupsOf(f: SavingForecast, saving: SavingView | null, more: number, ahead: Ahead): ForecastGroup[] {
  const known = (saving?.months ?? []).filter((m) => m.rate !== null).slice(-BACK[ahead]).map((m) => ({ m, open: false }));
  const running = saving?.now?.end;
  const groups = [...known, ...(running && running.rate !== null ? [{ m: running, open: true }] : [])].map(({ m, open }): ForecastGroup => {
    const facts = [open ? `voraussichtlich ${percentOf(m.rate!)} bis Monatsende` : `${percentOf(m.rate!)} gemessen`, m.left >= 0 ? `${euros(m.left)} übrig` : `${euros(-m.left)} zu viel ausgegeben`];
    return group(m.month, [{ series: MEASURED, value: m.rate! }], facts, open);
  });
  for (const m of f.months.slice(0, ahead)) {
    const after = (m.left + more) / m.income;
    const [low, high] = [m.low / m.income, m.high / m.income];
    groups.push(group(m.month, [{ series: BEFORE, value: m.left / m.income }, ...(more > 0 ? [{ series: AFTER, value: after }] : [])], [
      `vorher ${percentOf(m.left / m.income)} (${euros(m.left)})`, ...(more > 0 ? [`nach Optimierungen ${percentOf(after)} (${euros(m.left + more)})`] : []),
      ...(m.due >= 1 ? [`Verträge für ${euros(m.due)} fällig`] : []), `ohne Änderung in acht von zehn Fällen zwischen ${percentOf(low)} und ${percentOf(high)}`,
    ]));
  }
  // Das Jahr steht nur am Anfang und im Januar.
  return groups.map((g, i) => ({ ...g, sub: i === 0 || g.key.endsWith('-01') ? `’${g.key.slice(2, 4)}` : ' ' }));
}

const group = (month: string, bars: BarGroup['bars'], facts: string[], open = false): ForecastGroup => ({ key: month.slice(0, 7), label: labelOf(month), title: monthOf(month), bars, facts, text: `${monthOf(month)}: ${facts.join(', ')}`, open });

/** Monat, in dem deutlich mehr fällig wird als sonst: Dort ist ein niedriger Balken kein Ausrutscher. */
export function heaviest(f: SavingForecast): { month: string; due: number; usual: number } | null {
  const due = f.months.map((m) => m.due).sort((a, b) => a - b);
  const [usual, top] = [due[Math.floor(due.length / 2)], f.months.reduce((a, b) => (b.due > a.due ? b : a))];
  return top.due - usual >= Math.max(noticeable(top.income), 0.05 * top.income) ? { month: top.month, due: top.due, usual } : null;
}
