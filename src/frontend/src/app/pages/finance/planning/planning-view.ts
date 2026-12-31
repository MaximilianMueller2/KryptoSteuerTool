import { BudgetView, LiquidityMonth, LiquidityView } from '../../../core/api/finance-api';
import { dayNumber } from '../../../core/charts/scales';
import { euros, monthOf, noticeable } from '../budget/budget-view';

export type ChangeKind = 'once' | 'monthly' | 'less' | 'more';
/** Gedachte Änderung. `from`: Monat (JJJJ-MM); `months`: Dauer, `null` für immer; bei einer einmaligen Ausgabe ohne Bedeutung. */
export interface Change { kind: ChangeKind; amount: number; from: string; months: number | null }

export const KINDS: { id: ChangeKind; label: string; icon: string }[] = [
  { id: 'once', label: 'Etwas kaufen', icon: 'shopping_cart' },
  { id: 'monthly', label: 'Mehr Kosten im Monat', icon: 'event_repeat' },
  { id: 'less', label: 'Weniger Einkommen', icon: 'trending_down' },
  { id: 'more', label: 'Mehr übrig im Monat', icon: 'trending_up' },
];

const indexOf = (month: string): number => +month.slice(0, 4) * 12 + +month.slice(5, 7);

/** Was die Änderung bis zum Ende dieses Monats ausmacht. */
export function effectOf(c: Change, day: string): number {
  const passed = indexOf(day) - indexOf(c.from) + 1;
  if (passed <= 0) return 0;
  return c.kind === 'once' ? -c.amount : (c.kind === 'more' ? 1 : -1) * c.amount * Math.min(passed, c.months ?? passed);
}

export const changed = (months: LiquidityMonth[], changes: Change[]): LiquidityMonth[] => months.map((m) => {
  const by = changes.reduce((s, c) => s + effectOf(c, m.day), 0);
  return { ...m, expected: m.expected + by, low: m.low + by, high: m.high + by };
});

export type Level = 'yes' | 'reserve' | 'risky' | 'no';
export interface Verdict { level: Level; month: LiquidityMonth }

const least = (months: LiquidityMonth[], value: (m: LiquidityMonth) => number): LiquidityMonth => months.reduce((a, b) => (value(b) < value(a) ? b : a));

/** `keep`: was übrig bleiben soll, also Reserve und Geld für Ziele. */
export function verdictOf(months: LiquidityMonth[], keep: number): Verdict {
  const [expected, low] = [least(months, (m) => m.expected), least(months, (m) => m.low)];
  if (expected.expected < 0) return { level: 'no', month: expected };
  if (low.low < 0) return { level: 'risky', month: low };
  return expected.expected < keep ? { level: 'reserve', month: expected } : { level: 'yes', month: expected };
}

/** Geld, das nicht angetastet werden soll. */
export const keepOf = (b: BudgetView): number => (b.reserve?.target ?? 0) + (b.reserve?.forGoals ?? 0);

/** Erster Monat, in dem die Ausgabe passt; `null`, wenn es im ganzen Jahr keinen gibt. */
export function earliest(months: LiquidityMonth[], others: Change[], amount: number, keep: number): string | null {
  const base = changed(months, others);
  return base.find((m, i) => verdictOf(base.slice(i).map((x) => ({ ...x, expected: x.expected - amount, low: x.low - amount })), keep).level === 'yes')?.day ?? null;
}

export interface Answer { level: Level; title: string; text: string }

export function answerOf(b: BudgetView, all: Change[], draft: Change | null): Answer {
  const [outlook, keep] = [b.outlook!, keepOf(b)];
  const { level, month } = verdictOf(changed(outlook.months, all), keep);
  const when = monthOf(month.day);
  const parts: string[] = [];
  if (level === 'no') parts.push(`Im ${when} würden etwa ${euros(-month.expected)} fehlen.`);
  else if (level === 'risky') parts.push(`Üblich reicht das Geld. Kommen teure Monate zusammen, wäre es bis ${when} aufgebraucht.`);
  else if (level === 'reserve') parts.push(`Im ${when} hättest du etwa ${euros(month.expected)} und damit ${euros(keep - month.expected)} weniger, als du für Reserve und Ziele behalten willst.`);
  else parts.push('Dein Guthaben bleibt das ganze Jahr über Reserve und Zielgeld.');
  if (level !== 'yes' && verdictOf(outlook.months, keep).level === level) parts.push('Zu wenig wäre es zeitweise auch ohne deine Änderung.');
  if (level !== 'yes' && draft?.kind === 'once') {
    const from = earliest(outlook.months, all.filter((c) => c !== draft), draft.amount, keep);
    parts.push(from ? `Ab ${monthOf(from)} passt es.` : 'In den nächsten zwölf Monaten passt es nicht.');
  }
  return { level, title: { yes: 'Das passt', reserve: 'Geht, kostet aber Reserve', risky: 'Wird knapp', no: 'Reicht nicht' }[level], text: parts.join(' ') };
}

/** Tageswerte fürs Schaubild, zwischen den Monatsenden gerade verbunden. */
export function daily(o: LiquidityView, months: LiquidityMonth[], value: (m: LiquidityMonth) => number, cash = o.cash): number[] {
  const start = dayNumber(o.today);
  const points = [{ at: 0, value: cash }, ...months.map((m) => ({ at: dayNumber(m.day) - start, value: value(m) }))].filter((p, i, all) => i === 0 || p.at > all[i - 1].at);
  const result: number[] = [];
  points.forEach((p, i) => {
    const before = points[i - 1];
    if (!before) result.push(p.value);
    else for (let d = before.at + 1; d <= p.at; d++) result.push(before.value + ((p.value - before.value) * (d - before.at)) / (p.at - before.at));
  });
  return result;
}

/** Monat, in dem deutlich mehr Verträge fällig werden als sonst. */
export function dearest(o: LiquidityView, income: number | null = null): { day: string; due: number; usual: number } | null {
  const full = o.months.slice(1);
  const usual = [...full].sort((a, b) => a.due - b.due)[full.length >> 1].due;
  const top = full.reduce((a, b) => (b.due > a.due ? b : a));
  return top.due > usual * 1.2 && top.due - usual >= noticeable(income) ? { day: top.day, due: top.due, usual } : null;
}
