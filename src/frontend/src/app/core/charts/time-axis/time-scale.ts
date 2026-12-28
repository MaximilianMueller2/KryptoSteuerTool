/** Teilt eine Zeitspanne für die Achse ein, ohne Angular. Oben steht die feine Einheit, darunter die grobe: Monate über Jahren, Tage über Monaten, Stunden über Tagen. */

const HOUR = 3_600_000;
const DAY = 24 * HOUR;
const MONTH = 30.44 * DAY;
/** So viel Platz braucht eine Beschriftung samt Abstand, je Buchstabe und mindestens. */
const LETTER = 6.6;
const MIN_LABEL = 34;
/** Enger stehen Striche nicht. */
const MIN_TICK = 4;
/** Bis hierhin gibt es Tage, danach Monate. */
const DAYS_UNTIL = 75;
const HOURS_UNTIL = 3;

export interface TimeAxis {
  ticks: { x: number; big: boolean }[];
  labels: { x: number; text: string }[];
  /** Zweite Zeile, jeweils mittig im sichtbaren Teil ihres Zeitraums. */
  periods: { x: number; text: string }[];
  /** Beginn eines neuen Zeitraums der zweiten Zeile, für eine feine Linie durch das Schaubild. */
  starts: number[];
}

const MONTHS = ['Jan', 'Feb', 'Mär', 'Apr', 'Mai', 'Jun', 'Jul', 'Aug', 'Sep', 'Okt', 'Nov', 'Dez'];
/** Tage im Monat, die eine Beschriftung bekommen, vom dichtesten zum lockersten Muster. */
const DAY_SETS = [1, 2, 5, 10, 15].map((step) => ({ step, days: step === 1 ? null : step === 2 ? [1, 3, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23, 25, 27, 29] : step === 5 ? [1, 5, 10, 15, 20, 25] : step === 10 ? [1, 10, 20] : [1, 15] }));

interface Moment { ms: number; year: number; month: number; day: number; hour: number }

/** Kalender in UTC (Tageskurse) oder in der Zeit des Geräts (Stundenkerzen). */
const calendar = (local: boolean) => (year: number, month: number, day = 1, hour = 0): Moment => {
  const at = local ? new Date(year, month, day, hour) : new Date(Date.UTC(year, month, day, hour));
  return local ? { ms: at.getTime(), year: at.getFullYear(), month: at.getMonth(), day: at.getDate(), hour: at.getHours() } : { ms: at.getTime(), year: at.getUTCFullYear(), month: at.getUTCMonth(), day: at.getUTCDate(), hour: at.getUTCHours() };
};

/** Achse von `from` bis `to` (Millisekunden) auf `width` Bildpunkten; alle `x` zählen ab dem linken Rand des Schaubilds. */
export function timeAxis(from: number, to: number, width: number, local = false): TimeAxis {
  const [at, scale] = [calendar(local), width / Math.max(1, to - from)];
  const x = (ms: number) => (ms - from) * scale;
  const first = new Date(from);
  const [year, month, day] = local ? [first.getFullYear(), first.getMonth(), first.getDate()] : [first.getUTCFullYear(), first.getUTCMonth(), first.getUTCDate()];
  const inside = (m: Moment) => m.ms >= from && m.ms <= to;
  /** Alle Zeitpunkte ab dem Beginn des angeschnittenen Zeitraums bis einen hinter das Ende. */
  const series = (make: (i: number) => Moment): Moment[] => {
    const list: Moment[] = [];
    for (let i = 0; ; i++) {
      const next = make(i);
      list.push(next);
      if (next.ms > to) return list;
    }
  };
  const label = (m: Moment, text: string) => ({ x: x(m.ms), text });
  /** Links und rechts vom Schaubild ist etwas Rand, in den eine Beschriftung ragen darf. */
  const fits = (l: { x: number; text: string }) => { const half = (l.text.length * LETTER) / 2; return l.x >= half - 10 && l.x <= width + 14 - half; };
  const years = series((i) => at(year + i, 0));
  const months = series((i) => at(year, month + i));
  const span = to - from;

  if (local && span <= HOURS_UNTIL * DAY) {
    const days = series((i) => at(year, month, day + i));
    const step = [1, 2, 3, 6, 12].find((s) => s * HOUR * scale >= 40) ?? 12;
    const hours = days.slice(0, -1).flatMap((d) => Array.from({ length: 24 }, (_, h) => at(d.year, d.month, d.day, h))).filter(inside);
    return {
      ticks: hours.filter((h) => h.hour % step === 0 || HOUR * scale >= MIN_TICK).map((h) => ({ x: x(h.ms), big: h.hour === 0 })),
      labels: hours.filter((h) => h.hour % step === 0).map((h) => label(h, `${h.hour} Uhr`)).filter(fits),
      ...periods(days, (d) => `${d.day}. ${MONTHS[d.month]} ${d.year}`),
    };
  }
  if (span <= DAYS_UNTIL * DAY) {
    const all = series((i) => at(year, month, day + i)).filter(inside);
    const set = DAY_SETS.find((s) => s.step * DAY * scale >= MIN_LABEL - 6) ?? DAY_SETS[DAY_SETS.length - 1];
    return {
      ticks: all.filter((d) => DAY * scale >= MIN_TICK || !set.days || set.days.includes(d.day)).map((d) => ({ x: x(d.ms), big: d.day === 1 })),
      labels: all.filter((d) => !set.days || set.days.includes(d.day)).map((d) => label(d, `${d.day}.`)).filter(fits),
      ...periods(months, (m) => `${MONTHS[m.month]} ${m.year}`),
    };
  }
  const step = [1, 3, 6].find((s) => s * MONTH * scale >= MIN_LABEL);
  const every = MONTH * scale >= MIN_TICK ? 1 : 3 * MONTH * scale >= MIN_TICK ? 3 : 12;
  const ticks = months.filter((m) => inside(m) && m.month % every === 0).map((m) => ({ x: x(m.ms), big: m.month === 0 }));
  const row = periods(years, (y) => String(y.year));
  // Für Monate ist kein Platz: Die Jahre rücken in die erste Zeile.
  if (!step) return { ticks, labels: row.periods, periods: [], starts: row.starts };
  return { ticks, labels: months.filter((m) => inside(m) && m.month % step === 0).map((m) => label(m, MONTHS[m.month])).filter(fits), ...row };

  function periods(edges: Moment[], name: (m: Moment) => string): Pick<TimeAxis, 'periods' | 'starts'> {
    // Zu schmale Zeiträume bekommen keinen Namen; sind alle zu schmal, nur jeder zweite, vierte und so weiter.
    const parts = edges.slice(0, -1).map((e, i) => ({ text: name(e), order: e.year, left: Math.max(0, x(e.ms)), right: Math.min(width, x(edges[i + 1].ms)) }));
    const room = (text: string) => text.length * LETTER + 6;
    const wide = Math.max(...parts.map((p) => p.right - p.left));
    const skip = [1, 2, 4, 8, 16].find((s) => s * wide >= room(parts[0].text)) ?? 16;
    return {
      periods: parts.filter((p) => (skip === 1 ? p.right - p.left >= room(p.text) : p.order % skip === 0 && p.right - p.left >= wide * 0.6)).map((p) => ({ x: (p.left + p.right) / 2, text: p.text })),
      starts: edges.filter(inside).map((e) => x(e.ms)).filter((v) => v > 1 && v < width - 1),
    };
  }
}
