/** Rechenhelfer der Schaubilder, ohne Angular. Tage sind Nummern ab einem Starttag, Datumsangaben „JJJJ-MM-TT“ in UTC. */

const DAY_MS = 86_400_000;

export function dayNumber(day: string): number {
  return Date.parse(`${day.slice(0, 10)}T00:00:00Z`) / DAY_MS;
}

export function addDays(day: string, days: number): string {
  return new Date((dayNumber(day) + days) * DAY_MS).toISOString().slice(0, 10);
}

export function daysBetween(from: string, to: string): number {
  return dayNumber(to) - dayNumber(from);
}

const dateFormat = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' });
const monthFormat = new Intl.DateTimeFormat('de-DE', { month: 'short', year: 'numeric', timeZone: 'UTC' });
const shortDay = new Intl.DateTimeFormat('de-DE', { day: 'numeric', month: 'short', timeZone: 'UTC' });
export const formatDay = (day: string): string => dateFormat.format(new Date(dayNumber(day) * DAY_MS));
export const formatMonth = (day: string): string => monthFormat.format(new Date(dayNumber(day) * DAY_MS));
/** „Sept. bis Dez. 2026“ oder „Apr. 2029 bis Jan. 2030“. */
export const monthSpan = (start: string, end: string): string => {
  const [from, to, year] = [formatMonth(start), formatMonth(end), end.slice(0, 4)];
  return from === to ? to : `${start.slice(0, 4) === year ? from.replace(` ${year}`, '') : from} bis ${to}`;
};
/** „28. Dez. bis 14. Jan.“ */
export const daySpan = (start: string, end: string): string => [...new Set([start, end].map((d) => shortDay.format(new Date(dayNumber(d) * DAY_MS))))].join(' bis ');

const plain = [0, 1, 2].map((d) => new Intl.NumberFormat('de-DE', { minimumFractionDigits: d, maximumFractionDigits: d }));

/** Dollarbetrag mit sinnvoller Genauigkeit: 84.250 $, 12,50 $, 0,08 $. */
export const formatUsd = (v: number): string => `${plain[Math.abs(v) >= 100 ? 0 : 2].format(v)} $`;
const tiny = new Intl.NumberFormat('de-DE', { maximumSignificantDigits: 4 });
/** Coin-Kurs in Dollar; kleine Kurse behalten vier gültige Stellen: 49.907 $, 61,37 $, 0,8009 $, 0,00000385 $. */
export const formatPrice = (v: number): string => `${Math.abs(v) >= 1 ? formatUsd(v).replace(' $', '') : tiny.format(v)}\u00a0$`;
/** Eurobetrag wie {@link formatUsd}. */
export const formatEur = (v: number): string => `${plain[Math.abs(v) >= 100 ? 0 : 2].format(v).replace('-', '−')} €`;

/** Kurzform für Achsen und große Summen: 0,1 $, 20 $, 100 Tsd. $, 1,2 Mio. $. */
export const formatUsdShort = (v: number): string => `${shortNumber(v)} $`;
export const formatEurShort = (v: number): string => `${shortNumber(v)} €`;

function shortNumber(v: number): string {
  for (const [limit, unit] of [[1e9, 'Mrd.'], [1e6, 'Mio.'], [1e4, 'Tsd.']] as const) {
    if (Math.abs(v) >= limit) return `${trim(v / (unit === 'Tsd.' ? 1e3 : limit))} ${unit}`;
  }
  return trim(v);
}

const short = new Intl.NumberFormat('de-DE', { maximumSignificantDigits: 3 });
const trim = (v: number): string => short.format(v);

export const formatPercent = (v: number, digits = 1): string => `${plain[digits as 0 | 1 | 2].format(v)} %`;
export const formatNumber = (v: number, digits = 0): string => plain[digits as 0 | 1 | 2].format(v);

/** Runde Werte für eine lineare Achse, höchstens etwa `count`. */
export function linearTicks(min: number, max: number, count: number): number[] {
  const raw = (max - min) / Math.max(1, count);
  const power = 10 ** Math.floor(Math.log10(raw));
  const step = [1, 2, 2.5, 5, 10].map((m) => m * power).find((s) => s >= raw) ?? raw;
  const ticks: number[] = [];
  for (let v = Math.ceil(min / step) * step; v <= max + step * 1e-9; v += step) ticks.push(Number(v.toPrecision(12)));
  return ticks;
}

/** Zehnerpotenzen; reicht die Spanne nicht für drei davon, zusätzlich 2 und 5. */
export function logTicks(min: number, max: number): number[] {
  const pick = (factors: number[]): number[] => {
    const ticks: number[] = [];
    for (let e = Math.floor(Math.log10(min)); e <= Math.ceil(Math.log10(max)); e++) {
      for (const f of factors) {
        const v = Number((f * 10 ** e).toPrecision(3));
        if (v >= min && v <= max) ticks.push(v);
      }
    }
    return ticks;
  };
  const decades = pick([1]);
  if (decades.length >= 3) return decades;
  const fine = pick([1, 2, 5]);
  return fine.length >= 3 ? fine : linearTicks(min, max, 4);
}

/** Beschriftungen der Zeitachse: Jahre, bei kurzen Zeiträumen Monate, bei wenigen Wochen Tage. */
export function dateTicks(start: string, from: number, to: number, count: number): { index: number; label: string }[] {
  if (to - from < 62) {
    const every = [1, 2, 7, 14, 28].find((s) => (to - from) / s <= count) ?? 28;
    return Array.from({ length: to - from + 1 }, (_, i) => from + i).filter((i) => i % every === 0)
      .map((index) => ({ index, label: shortDay.format(new Date((dayNumber(start) + index) * DAY_MS)) }));
  }
  const first = new Date((dayNumber(start) + from) * DAY_MS);
  const months = (to - from) / 30.44;
  const step = [1, 2, 3, 6, 12, 24, 48].find((s) => months / s <= count) ?? 48;
  const ticks: { index: number; label: string }[] = [];
  for (let m = first.getUTCFullYear() * 12 + first.getUTCMonth(); ; m++) {
    const anchor = step > 12 ? m - 2009 * 12 : m;
    if (anchor % step !== 0) continue;
    const day = `${Math.floor(m / 12)}-${String((m % 12) + 1).padStart(2, '0')}-01`;
    const index = daysBetween(start, day);
    if (index > to) return ticks;
    if (index >= from) ticks.push({ index, label: step >= 12 ? day.slice(0, 4) : formatMonth(day) });
  }
}

/** Behält je Bildpunkt den kleinsten und größten Wert, damit Spitzen sichtbar bleiben. */
export function thin(values: readonly (number | null | undefined)[], from: number, to: number, maxPoints: number): number[] {
  const size = Math.max(1, Math.ceil((to - from + 1) / Math.max(1, maxPoints / 2)));
  const keep: number[] = [];
  for (let b = from; b <= to; b += size) {
    let low = -1;
    let high = -1;
    for (let i = b; i < b + size && i <= to; i++) {
      const v = values[i];
      if (v === null || v === undefined) continue;
      if (low < 0 || v < values[low]!) low = i;
      if (high < 0 || v > values[high]!) high = i;
    }
    if (low < 0) continue;
    keep.push(Math.min(low, high));
    if (low !== high) keep.push(Math.max(low, high));
  }
  if (values[to] !== null && values[to] !== undefined && keep[keep.length - 1] !== to) keep.push(to);
  return keep;
}

/** Wert auf der Höhe `y`, gerundet auf das, was ein Bildpunkt überhaupt auflöst: 183.000 $ statt 183.412 $. */
export function valueAtPixel(at: (y: number) => number, y: number): number {
  const value = at(y);
  const step = 10 ** Math.floor(Math.log10(Math.abs(at(y - 1) - value) || 1));
  return Number((Math.round(value / step) * step).toPrecision(12));
}
