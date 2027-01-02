import { SavingLevel, SavingMonth, SavingView } from '../../../core/api/finance-api';
import { euros, monthOf, noticeable } from '../budget/budget-view';

export const percentOf = (share: number): string => `${(Math.round(share * 100) || 0).toString().replace('-', '−')} %`;

/** Wort und Farbe je Stufe; im laufenden Monat ist noch nichts entschieden. */
const WORDS: Record<SavingLevel, { done: string; running: string; css: string }> = {
  Kept: { done: 'Gehalten', running: 'Auf Kurs', css: 'kept' },
  Close: { done: 'Knapp verfehlt', running: 'Es wird knapp', css: 'close' },
  Under: { done: 'Deutlich verfehlt', running: 'Deutlich unter Plan', css: 'under' },
  Missed: { done: 'Weit verfehlt', running: 'Weit unter Plan', css: 'missed' },
};
export const wordOf = (level: SavingLevel, running: boolean): { word: string; css: string } => ({ word: running ? WORDS[level].running : WORDS[level].done, css: WORDS[level].css });

/** Dieselben Grenzen wie auf dem Server, als Teil des Ziels. Der Tacho reicht bis zum Anderthalbfachen. */
const [UNDER, CLOSE, KEPT, END] = [0.25, 0.75, 0.98, 1.5];
export const levelOf = (left: number, target: number): SavingLevel => (left >= KEPT * target ? 'Kept' : left >= CLOSE * target ? 'Close' : left >= UNDER * target ? 'Under' : 'Missed');
export const ZONES = [{ color: 'var(--ks-low)', to: UNDER / END }, { color: 'color-mix(in srgb, var(--ks-low) 45%, var(--ks-mid))', to: CLOSE / END }, { color: 'var(--ks-mid)', to: KEPT / END }, { color: 'var(--ks-ok)', to: 1 }];
export const positionOf = (left: number, target: number): number => Math.max(0, Math.min(1, left / target / END));

export interface SavingReading {
  rate: number; /** Ziel als Anteil und in Euro; `null` ohne Ziel. */ agreed: number | null; target: number | null;
  left: number; income: number; level: SavingLevel | null; running: boolean; /** Volle Monate, die zählen, und wie viele davon gehalten sind. */ months: number; kept: number;
}

/** Fasst die gewählten Monate zusammen; `keys` wie „2026-05“. Der laufende Monat zählt nur für sich, nie im Jahr. */
export function readingOf(s: SavingView, keys: string[]): SavingReading | null {
  const of = (list: SavingMonth[], running: boolean): SavingReading | null => {
    const [income, left] = [list.reduce((x, m) => x + m.income, 0), list.reduce((x, m) => x + m.left, 0)];
    if (income <= 0) return null;
    const target = list.every((m) => m.target !== null) ? list.reduce((x, m) => x + m.target!, 0) : null;
    return { rate: left / income, agreed: target === null ? null : target / income, target, left, income, level: target ? levelOf(left, target) : null, running, months: list.length, kept: list.filter((m) => m.level === 'Kept').length };
  };
  if (keys.length === 1 && s.now?.end.month.startsWith(keys[0])) return of([s.now.end], true);
  return of(s.months.filter((m) => keys.includes(m.month.slice(0, 7)) && m.income > 0), false);
}

/** Ab hier ist eine Veränderung mehr als Zufall: 5 % und 2 % vom Einkommen. */
const moved = (from: number, to: number, income: number): number => (from > 0 && Math.abs(to - from) >= Math.max(noticeable(income), from * 0.05) ? to - from : 0);

/** Blieb drei Monate in Folge deutlich mehr übrig als das Ziel, das nächste runde Ziel in Prozent. */
export function raiseOf(s: SavingView): { lowest: number; to: number } | null {
  const last = s.months.slice(-3);
  if (last.length < 3 || last.some((m) => m.target === null || m.level !== 'Kept')) return null;
  const agreed = last.reduce((x, m) => x + m.target!, 0) / last.reduce((x, m) => x + m.income, 0);
  const lowest = Math.min(...last.map((m) => m.rate!));
  const to = Math.floor((lowest * 100) / 5) * 5;
  return lowest - agreed >= 0.03 && to > agreed * 100 ? { lowest, to } : null;
}

/** Wie sich Einkommen und Ausgaben im letzten halben Jahr bewegt haben; `null`, wenn sich nichts Nennenswertes tat. */
export function driftOf(s: SavingView): string | null {
  if (!s.drift) return null;
  const [earned, spent] = [moved(s.drift.incomeBefore, s.drift.incomeNow, s.drift.incomeNow), moved(s.drift.spentBefore, s.drift.spentNow, s.drift.incomeNow)];
  if (earned > 0 && spent > 0) return `Dein Einkommen stieg um ${euros(earned)} im Monat, deine Ausgaben um ${euros(spent)}. ${spent >= earned ? 'Vom Mehr blieb nichts übrig.' : `Vom Mehr bleiben dir ${euros(earned - spent)}.`}`;
  if (spent > 0) return `Du gibst ${euros(spent)} im Monat mehr aus als im halben Jahr davor, ${earned < 0 ? 'obwohl dein Einkommen gesunken ist' : 'bei etwa gleichem Einkommen'}.`;
  return spent < 0 ? `Du gibst ${euros(-spent)} im Monat weniger aus als im halben Jahr davor.` : null;
}

/** Vorschläge rund um das, was bisher übrig blieb: etwas leichter bis deutlich mehr. */
export function choicesOf(usual: number | null): number[] {
  const first = Math.min(65, Math.max(5, Math.round((usual ?? 0) * 20) * 5 - 10));
  return [0, 5, 10, 15, 20, 25].map((step) => first + step);
}

export const agreedText = (s: SavingView): string | null => (s.percent !== null ? `${s.percent.toLocaleString('de-DE')} % deines Einkommens` : s.eur !== null ? `${euros(s.eur)} im Monat` : null);
export { euros, monthOf };
