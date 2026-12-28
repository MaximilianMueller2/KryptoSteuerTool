import type { TimeAxis } from './time-scale';

/** Zeitachse für Kerzen mit Handelspausen, ohne Angular: Jede Kerze ist gleich breit, Nächte und Wochenenden brauchen keinen Platz. */

const MONTHS = ['Jan', 'Feb', 'Mär', 'Apr', 'Mai', 'Jun', 'Jul', 'Aug', 'Sep', 'Okt', 'Nov', 'Dez'];
const LETTER = 6.6;
const MIN_LABEL = 34;
/** So wenige Tage werden in Stunden geteilt, so viele noch in Tage. */
const HOURS_UNTIL = 4;
const DAYS_UNTIL = 75;

interface Parts { year: number; month: number; day: number; hour: number }
interface Level { key: (p: Parts) => string; text: (p: Parts) => string }

const YEAR: Level = { key: (p) => `${p.year}`, text: (p) => `${p.year}` };
const MONTH: Level = { key: (p) => `${p.year}-${p.month}`, text: (p) => `${MONTHS[p.month]} ${p.year}` };
const DAY: Level = { key: (p) => `${p.year}-${p.month}-${p.day}`, text: (p) => `${p.day}. ${MONTHS[p.month]} ${p.year}` };
const HOUR: Level = { key: (p) => `${p.year}-${p.month}-${p.day}-${p.hour}`, text: (p) => `${p.hour} Uhr` };

/**
 * @param times Beginn der sichtbaren Kerzen in Millisekunden.
 * @param x Lage der Kerze mit dieser Stelle innerhalb von `times`, ab dem linken Rand des Schaubilds.
 * @param local Stunden zählen in der Zeit des Geräts, Tage und Wochen in UTC.
 */
export function sessionAxis(times: number[], x: (index: number) => number, width: number, local: boolean): TimeAxis {
  if (times.length === 0) return { ticks: [], labels: [], periods: [], starts: [] };
  const parts = times.map((ms): Parts => {
    const d = new Date(ms);
    return local ? { year: d.getFullYear(), month: d.getMonth(), day: d.getDate(), hour: d.getHours() } : { year: d.getUTCFullYear(), month: d.getUTCMonth(), day: d.getUTCDate(), hour: 0 };
  });
  /** Erste Kerze jedes Zeitraums. */
  const edges = (level: Level) => parts.flatMap((p, i) => (i === 0 || level.key(p) !== level.key(parts[i - 1]) ? [i] : []));
  const days = edges(DAY).length;
  const [fine, coarse, short]: [Level, Level, (p: Parts) => string] = local && days <= HOURS_UNTIL ? [HOUR, DAY, HOUR.text]
    : days <= DAYS_UNTIL ? [DAY, MONTH, (p) => `${p.day}.`] : [MONTH, YEAR, (p) => MONTHS[p.month]];
  const [marks, big] = [edges(fine), edges(coarse)];

  const labels: { x: number; text: string }[] = [];
  for (const i of marks) {
    // Der angeschnittene erste Zeitraum begann schon vor dem Ausschnitt.
    if (i === 0 && fine !== HOUR) continue;
    const label = { x: x(i), text: short(parts[i]) };
    const half = (label.text.length * LETTER) / 2;
    const before = labels.at(-1);
    if (label.x < half - 10 || label.x > width + 14 - half || (before && label.x - before.x < Math.max(MIN_LABEL, 2 * half + 6))) continue;
    labels.push(label);
  }

  const end = x(times.length - 1);
  return {
    ticks: marks.filter((i) => i > 0).map((i) => ({ x: x(i), big: big.includes(i) })),
    labels,
    periods: big.map((i, k) => ({ left: Math.max(0, x(i)), right: k + 1 < big.length ? x(big[k + 1]) : end, text: coarse.text(parts[i]) }))
      .filter((p) => p.right - p.left >= p.text.length * LETTER + 6).map((p) => ({ x: (p.left + p.right) / 2, text: p.text })),
    starts: big.filter((i) => i > 0).map((i) => x(i)),
  };
}
