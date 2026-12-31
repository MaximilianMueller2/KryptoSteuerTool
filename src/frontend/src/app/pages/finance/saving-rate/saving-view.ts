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
export const ZONES = [{ color: 'var(--ks-low)', to: UNDER / END }, { color: 'var(--ks-c2)', to: CLOSE / END }, { color: 'var(--ks-mid)', to: KEPT / END }, { color: 'var(--ks-ok)', to: 1 }];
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

export interface SavingNote { id: string; icon: string; text: string }

/** Ab hier ist eine Veränderung mehr als Zufall: 5 % und 2 % vom Einkommen. */
const moved = (from: number, to: number, income: number): number => (from > 0 && Math.abs(to - from) >= Math.max(noticeable(income), from * 0.05) ? to - from : 0);
/** So viele Tage nach dem Gehalt gilt Sparen noch als „zuerst“. */
const SOON = 5;

/** Was beim Vermögensaufbau den Unterschied macht, aus den eigenen Zahlen. */
/** Vorschläge rund um das, was bisher übrig blieb: etwas leichter bis deutlich mehr. */
export function choicesOf(usual: number | null): number[] {
  const first = Math.min(65, Math.max(5, Math.round((usual ?? 0) * 20) * 5 - 10));
  return [0, 5, 10, 15, 20, 25].map((step) => first + step);
}

export function notesOf(s: SavingView): SavingNote[] {
  const notes: SavingNote[] = [];
  const last = s.months.slice(-3);
  const agreed = last.length === 3 && last.every((m) => m.target !== null) ? last.reduce((x, m) => x + m.target!, 0) / last.reduce((x, m) => x + m.income, 0) : null;
  if (agreed !== null && last.every((m) => m.level === 'Kept')) {
    const lowest = Math.min(...last.map((m) => m.rate!));
    const more = Math.floor((lowest * 100) / 5) * 5;
    if (lowest - agreed >= 0.03 && more > agreed * 100) notes.push({ id: 'raise', icon: 'trending_up', text: `Drei Monate in Folge blieb mehr übrig als dein Ziel, nie unter ${percentOf(lowest)}. Du könntest dein Ziel auf ${more} % anheben.` });
  }
  if (s.drift) {
    const [earned, spent] = [moved(s.drift.incomeBefore, s.drift.incomeNow, s.drift.incomeNow), moved(s.drift.spentBefore, s.drift.spentNow, s.drift.incomeNow)];
    if (earned > 0 && spent > 0) notes.push({ id: 'drift', icon: 'stacked_line_chart', text: `Dein Einkommen stieg im letzten halben Jahr um ${euros(earned)} im Monat, deine Ausgaben um ${euros(spent)}. ${spent >= earned ? 'Vom Mehr blieb nichts übrig.' : `Vom Mehr bleiben dir ${euros(earned - spent)}.`}` });
    else if (spent > 0) notes.push({ id: 'drift', icon: 'stacked_line_chart', text: `Du gibst ${euros(spent)} im Monat mehr aus als im halben Jahr davor, ${earned < 0 ? 'obwohl dein Einkommen gesunken ist' : 'bei etwa gleichem Einkommen'}.` });
    else if (spent < 0) notes.push({ id: 'drift', icon: 'thumb_up', text: `Du gibst ${euros(-spent)} im Monat weniger aus als im halben Jahr davor.` });
  }
  if (s.savesAfter !== null && s.savesAfter > SOON) notes.push({ id: 'first', icon: 'event_available', text: `Vom Gehalt bis zum Sparen vergehen bei dir meist ${s.savesAfter} Tage. Mit einem Dauerauftrag am Gehaltstag ist das Geld zur Seite gelegt, bevor es ausgegeben wird.` });
  if (s.fixed !== null && s.income) notes.push({ id: 'fixed', icon: 'lock', text: `${percentOf(s.fixed / s.income)} deines Einkommens sind durch Verträge und feste Kosten gebunden, das sind ${euros(s.fixed)} im Monat. Einmal gesenkt, wirkt das jeden Monat.` });
  return notes;
}

export const agreedText = (s: SavingView): string | null => (s.percent !== null ? `${s.percent.toLocaleString('de-DE')} % deines Einkommens` : s.eur !== null ? `${euros(s.eur)} im Monat` : null);
export { euros, monthOf };
