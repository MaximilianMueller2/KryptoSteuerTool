import { BitcoinView, DayValue } from '../../core/api/bitcoin-api';
import { daysBetween } from '../../core/charts/scales';
import { indexOf, lastIndex } from './bitcoin-readings';

/** Was Bitcoin nach Zinsschritten und während der Anleihekäufe der US-Notenbank tat. Reine Funktionen über den geladenen Daten. */

export type RateEvent = 'midterm' | 'firstHike' | 'firstCut';

/** Tage, an denen ein Zinsschritt wirksam wurde. */
export function rateSteps(rates: readonly DayValue[]): { day: string; up: boolean }[] {
  return rates.flatMap((r, i) => (i > 0 && r.value !== rates[i - 1].value ? [{ day: r.day, up: r.value > rates[i - 1].value }] : []));
}

/** Zinsschritte einer Art, älteste zuerst. „Erste“ heißt: Der Schritt davor ging in die andere Richtung. */
export function rateEvents(rates: readonly DayValue[], kind: RateEvent): string[] {
  const steps = rateSteps(rates);
  if (kind === 'midterm') return steps.filter((s) => s.up && s.day.slice(5, 7) === '09' && Number(s.day.slice(0, 4)) % 4 === 2).map((s) => s.day);
  const up = kind === 'firstHike';
  // Vor der ersten Erhöhung 2015 lag der Zins sieben Jahre bei null.
  return steps.filter((s, i) => s.up === up && (i === 0 ? up : steps[i - 1].up !== up)).map((s) => s.day);
}

export interface RoiLine { day: string; running: boolean; values: (number | null)[] }

/** Kurs als Vielfaches des Werts am Tag des Ereignisses; `smooth` glättet über so viele Tage. */
export function roiAfter(v: BitcoinView, days: readonly string[], length: number, smooth = 1): RoiLine[] {
  return days.flatMap((day) => {
    const from = indexOf(v, day);
    if (from < 0 || from >= lastIndex(v)) return [];
    const count = Math.min(length, lastIndex(v) - from) + 1;
    const mean = (i: number) => {
      const part = v.closes.slice(Math.max(0, i - smooth + 1), i + 1);
      return part.reduce((a, b) => a + b, 0) / part.length;
    };
    return [{ day, running: count <= length, values: Array.from({ length: count }, (_, i) => mean(from + i) / mean(from)) }];
  });
}

/** Durchschnitt der früheren Verläufe; der laufende zählt nicht mit, damit man ihn damit vergleichen kann. */
export function averageRoi(lines: readonly RoiLine[]): number[] {
  const past = lines.filter((l) => !l.running);
  return past.length < 2 ? [] : past[0].values.map((_, i) => past.reduce((sum, l) => sum + l.values[i]!, 0) / past.length);
}

export type BalanceMove = 'grow' | 'hold' | 'shrink';
export interface BalancePhase { move: BalanceMove; from: string; to: string; running: boolean; change: number | null }

/** Ab dieser Veränderung aufs Jahr gerechnet gilt die Bilanz als wachsend oder schrumpfend. */
const STEADY = 0.03;
const QUARTER = 91;
/** Kürzere Phasen sind Rauschen und zählen zur Phase davor. */
const SHORT = 60;

/** Phasen, in denen die Notenbank ihre Bilanz aufbaut, hält oder abbaut, gemessen an der Veränderung über ein Vierteljahr, dazu die Veränderung des Bitcoin-Kurses. */
export function balancePhases(v: BitcoinView): BalancePhase[] {
  const weeks = v.fedBalance;
  const raw: { move: BalanceMove; from: string }[] = [];
  let past = 0;
  weeks.forEach((w, i) => {
    while (past < i && daysBetween(weeks[past + 1]?.day ?? w.day, w.day) >= QUARTER) past++;
    const span = daysBetween(weeks[past].day, w.day);
    if (span < QUARTER) return;
    const growth = (Math.log(w.value / weeks[past].value) * 365) / span;
    const move = growth > STEADY ? 'grow' : growth < -STEADY ? 'shrink' : 'hold';
    if (raw.at(-1)?.move !== move) raw.push({ move, from: w.day });
  });
  const end = weeks.at(-1)?.day ?? '';
  const phases: { move: BalanceMove; from: string }[] = [];
  raw.forEach((p, i) => {
    const length = daysBetween(p.from, raw[i + 1]?.from ?? end);
    if (phases.at(-1)?.move !== p.move && (length >= SHORT || phases.length === 0)) phases.push(p);
  });
  return phases.map((p, i) => {
    const running = i === phases.length - 1;
    const to = running ? end : phases[i + 1].from;
    const [a, b] = [v.closes[indexOf(v, p.from)], v.closes[running ? lastIndex(v) : indexOf(v, to)]];
    return { ...p, to, running, change: a && b ? (b / a - 1) * 100 : null };
  });
}
