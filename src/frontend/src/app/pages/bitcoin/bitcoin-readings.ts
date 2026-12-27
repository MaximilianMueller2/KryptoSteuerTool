import { BitcoinView, CycleExtreme, DateRange, LiquidationLevel, LiquidationView } from '../../core/api/bitcoin-api';
import { addDays, dayNumber, daysBetween, formatDay, formatMonth, formatNumber, formatPercent, formatUsd, formatUsdShort } from '../../core/charts/scales';

/** Was die Schaubilder in einem Satz sagen. Reine Funktionen über den geladenen Daten. */

/** Anfangs gezeigte Zeitspanne der Schaubilder: ein Zyklus. */
export const START_DAYS = 4 * 365;

/** Bänder des Rainbow Charts von unten nach oben. */
export const RAINBOW_BANDS = [
  { name: 'Fire Sale', color: 'var(--ks-r0)' },
  { name: 'Very Cheap', color: 'var(--ks-r1)' },
  { name: 'Accumulate', color: 'var(--ks-r2)' },
  { name: 'Still Cheap', color: 'var(--ks-r3)' },
  { name: 'HODL', color: 'var(--ks-r4)' },
  { name: 'Is This a Bubble?', color: 'var(--ks-r5)' },
  { name: 'FOMO', color: 'var(--ks-r6)' },
  { name: 'Overheated', color: 'var(--ks-r7)' },
  { name: 'Maximum Bubble', color: 'var(--ks-r8)' },
] as const;

const GENESIS = dayNumber('2009-01-09');

export const lastIndex = (v: BitcoinView): number => v.closes.length - 1;
export const lastPrice = (v: BitcoinView): number => v.price?.usd ?? v.closes[lastIndex(v)];
export const indexOf = (v: BitcoinView, day: string): number => daysBetween(v.start!, day);
export const today = (v: BitcoinView): string => addDays(v.start!, lastIndex(v));

/** Verteilt Tageswerte mit Datum auf den gemeinsamen Tagesindex; `hold` behält den letzten Wert bis zum nächsten. */
export function align(v: BitcoinView, values: { day: string; value: number }[], hold = false): (number | null)[] {
  const result: (number | null)[] = Array(v.closes.length).fill(null);
  for (const p of values) {
    const i = indexOf(v, p.day);
    if (i >= 0 && i < result.length) result[i] = p.value;
    else if (hold && i < 0) result[0] = p.value;
  }
  if (hold) for (let i = 1; i < result.length; i++) result[i] ??= result[i - 1];
  return result;
}

/** Grenze `edge` (0 bis 9) des Regenbogens in Dollar je Tag, `days` Tage lang. */
export function rainbowEdge(v: BitcoinView, edge: number, days: number): number[] {
  const { slope, intercept, edges } = v.rainbow!;
  const first = dayNumber(v.start!) - GENESIS;
  return Array.from({ length: days }, (_, i) => 10 ** (intercept + slope * Math.log10(first + i) + edges[edge]));
}

export function rainbowBand(v: BitcoinView, index: number): string | null {
  const price = v.closes[index];
  if (!v.rainbow || !price) return null;
  const { slope, intercept, edges } = v.rainbow;
  const residual = Math.log10(price) - intercept - slope * Math.log10(dayNumber(v.start!) - GENESIS + index);
  const above = edges.filter((e) => residual >= e).length;
  return RAINBOW_BANDS[Math.min(RAINBOW_BANDS.length, Math.max(1, above)) - 1].name;
}

/** Lage im Regenbogen je Tag: 0 ist der untere Rand, 100 der obere. */
export function rainbowPositions(v: BitcoinView): number[] {
  const { slope, intercept, edges } = v.rainbow!;
  const first = dayNumber(v.start!) - GENESIS;
  const [low, high] = [edges[0], edges[edges.length - 1]];
  return v.closes.map((c, i) => ((Math.log10(c) - intercept - slope * Math.log10(first + i) - low) / (high - low)) * 100);
}

/** Abstand des Kurses zu einer Linie in Prozent. */
export const above = (v: BitcoinView, line: (number | null)[]): (number | null)[] => v.closes.map((c, i) => (line[i] ? (c / line[i] - 1) * 100 : null));

export interface CycleYears { title: string; years: { year: number; change: number; running: boolean }[]; current: boolean }

/** Kursveränderung je Kalenderjahr, geordnet nach der Stelle im Vierjahreszyklus (beginnend mit 2009, 2013, …). */
export function cycleYears(v: BitcoinView): CycleYears[] {
  const now = Number(today(v).slice(0, 4));
  return ['Top Year', 'Bear Year', 'Recovery Year', 'Halving Year'].map((title, i) => {
    const years = [];
    for (let year = 2009 + i; year <= now; year += 4) {
      const before = v.closes[indexOf(v, `${year - 1}-12-31`)];
      const end = year === now ? lastPrice(v) : v.closes[indexOf(v, `${year}-12-31`)];
      if (before && end) years.push({ year, change: (end / before - 1) * 100, running: year === now });
    }
    return { title, years, current: (now - 2009) % 4 === i };
  });
}

export function fearLabel(value: number): string {
  if (value < 25) return 'Extreme Fear';
  if (value < 46) return 'Fear';
  if (value < 55) return 'Neutral';
  return value < 75 ? 'Greed' : 'Extreme Greed';
}

export function gaugeLabel(value: number): string {
  if (value < 20) return 'Cold';
  if (value < 40) return 'Cool';
  if (value < 60) return 'Neutral';
  return value < 80 ? 'Hot' : 'Overheated';
}

export function strengthLabel(value: number): string {
  if (value <= -1) return 'Bearish';
  if (value < -0.25) return 'Slightly Bearish';
  if (value <= 0.25) return 'Neutral';
  return value < 1 ? 'Slightly Bullish' : 'Bullish';
}

export function allTimeHigh(v: BitcoinView): { index: number; price: number; drop: number } {
  let index = 0;
  v.closes.forEach((c, i) => {
    if (c > v.closes[index]) index = i;
  });
  const price = Math.max(v.closes[index], lastPrice(v));
  return { index, price, drop: (lastPrice(v) / price - 1) * 100 };
}

export const formatRange = (r: DateRange): string => `${formatMonth(r.from)} bis ${formatMonth(r.to)}`;

/** Prozentualer Abstand in Worten: „12,3 % über“. */
export function distance(price: number, line: number): string {
  const d = (price / line - 1) * 100;
  return `${formatPercent(Math.abs(d))} ${d >= 0 ? 'über' : 'unter'}`;
}

const last = (values: (number | null)[]): number | null => values[values.length - 1] ?? null;

/** Zu welchen der gewählten Durchschnitte der Kurs über oder unter liegt. */
export function averagesReading(v: BitcoinView, averages: { name: string; values: (number | null)[] }[]): string {
  const price = lastPrice(v);
  const known = averages.flatMap((a) => (last(a.values) ? [{ name: a.name, away: (price / last(a.values)! - 1) * 100 }] : []));
  if (known.length === 0) return averages.length ? 'Noch zu wenig Daten.' : 'Wähle unten einen Moving Average.';
  const list = (above: boolean) => known.filter((a) => a.away >= 0 === above).map((a) => `${a.name} (${above ? '+' : '−'}${formatPercent(Math.abs(a.away))})`).join(', ');
  return `Der Kurs liegt ${[['über', list(true)], ['unter', list(false)]].filter(([, names]) => names).map((p) => p.join(' ')).join(' und ')}.`;
}

/** Kurs als Vielfaches einer Linie. */
export const ratioTo = (v: BitcoinView, line: (number | null)[]): (number | null)[] => v.closes.map((c, i) => (line[i] ? c / line[i] : null));

/** Das Wievielfache des Balanced Price Bitcoin kostet und an wie viel Prozent aller Tage es günstiger war. */
export function balancedPosition(v: BitcoinView, ratio = ratioTo(v, v.lines.balanced)): { times: number; cheaper: number } | null {
  const [balanced, known] = [last(v.lines.balanced), ratio.filter((r) => r !== null)];
  if (!balanced) return null;
  const times = lastPrice(v) / balanced;
  return { times, cheaper: (known.filter((r) => r < times).length / known.length) * 100 };
}

export function balancedReading(v: BitcoinView, ratio: (number | null)[]): string {
  const now = balancedPosition(v, ratio);
  return now ? `Bitcoin kostet das ${formatNumber(now.times, 2)}-Fache des Balanced Price. Günstiger war es an ${formatPercent(now.cheaper, 0)} aller Tage.` : 'Noch zu wenig Daten.';
}

/** Wie weit die letzten Tiefs vom Balanced Price entfernt lagen. */
export function balancedLows(v: BitcoinView, ratio: (number | null)[]): string {
  const lows = v.extremes.filter((e) => !e.isTop && e.confirmed).slice(-3).flatMap((e) => (ratio[indexOf(v, e.day)] ? [`${e.day.slice(0, 4)} beim ${formatNumber(ratio[indexOf(v, e.day)]!, 2)}-fachen`] : []));
  return lows.length ? `Die letzten Tiefs lagen ${lows.join(', ')}.` : '';
}

export function supportReading(v: BitcoinView): string {
  const [sma, ema] = [last(v.lines.week20), last(v.lines.week21)];
  if (!sma || !ema) return 'Noch zu wenig Daten.';
  const price = lastPrice(v);
  if (price > Math.max(sma, ema)) return `Der Kurs liegt über dem Band (${formatUsd(Math.min(sma, ema))} bis ${formatUsd(Math.max(sma, ema))}), wie meist im Bull Market.`;
  if (price < Math.min(sma, ema)) return `Der Kurs liegt unter dem Band (${formatUsd(Math.min(sma, ema))} bis ${formatUsd(Math.max(sma, ema))}), wie meist im Bear Market.`;
  return 'Der Kurs liegt gerade im Band.';
}

export function multiplierReading(v: BitcoinView): string {
  const [low, high] = [last(v.lines.year2), last(v.lines.year2x5)];
  if (!low || !high) return 'Noch zu wenig Daten.';
  const price = lastPrice(v);
  if (price < low) return `Der Kurs liegt ${distance(price, low)} dem 2-Year MA. In früheren Zyklen war das die günstige Zone.`;
  if (price > high) return 'Der Kurs liegt über dem Fünffachen des 2-Year MA. In früheren Zyklen war das die überhitzte Zone.';
  return `Der Kurs liegt zwischen beiden Linien, ${distance(price, low)} dem 2-Year MA.`;
}

export function piReading(v: BitcoinView): string {
  const [fast, slow] = [last(v.lines.pi111), last(v.lines.pi350x2)];
  if (!fast || !slow) return 'Noch zu wenig Daten.';
  if (fast >= slow) return 'Die Linien haben sich gekreuzt: Das Top-Signal ist aktiv.';
  const crosses = v.piCrosses.length ? ` Zuletzt gekreuzt am ${formatDay(v.piCrosses[v.piCrosses.length - 1])}.` : '';
  return `Kein Signal: Die schnelle Linie liegt ${formatPercent((1 - fast / slow) * 100)} unter der langsamen.${crosses}`;
}

export function rateReading(v: BitcoinView): string {
  const rates = v.fedRate;
  if (!rates.length) return '';
  const now = rates[rates.length - 1].value;
  let i = rates.length - 1;
  while (i > 0 && rates[i - 1].value === now) i--;
  const range = `Aktuell ${formatPercent(now - 0.25, 2)} bis ${formatPercent(now, 2)}.`;
  if (i === 0) return range;
  const before = rates[i - 1].value;
  return `${range} Letzte Änderung am ${formatDay(rates[i].day)}: ${now > before ? 'erhöht' : 'gesenkt'} um ${formatPercent(Math.abs(now - before), 2)}-Punkte.`.replace(' %-Punkte', ' Prozentpunkte');
}

export function theoryReading(v: BitcoinView): string {
  const { nextLow, nextTop } = v.theory;
  if (nextLow) {
    const now = dayNumber(today(v));
    const when = now > dayNumber(nextLow.to) ? 'Dieser Zeitraum ist vorbei' : now >= dayNumber(nextLow.from) ? 'Dieser Zeitraum läuft gerade' : 'Dieser Zeitraum kommt noch';
    const low = v.extremes[v.extremes.length - 1];
    const soFar = low && !low.isTop && !low.confirmed ? ` Das bisherige Low lag am ${formatDay(low.day)} bei ${formatUsd(low.price)}.` : '';
    return `Nach dem Muster bisheriger Zyklen fällt das Cycle Low in die Zeit von ${formatRange(nextLow)}. ${when}.${soFar}`;
  }
  return nextTop ? `Nach dem Muster bisheriger Zyklen läge das nächste Cycle Top von ${formatRange(nextTop)}.` : 'Noch zu wenige Zyklen für ein Muster.';
}

export const extremeLabel = (e: CycleExtreme): string => `${e.isTop ? 'Top' : 'Low'} ${e.day.slice(0, 4)}${e.confirmed ? '' : ' (bisher)'}`;

/** Größte zusammenhängende Ansammlung auf einer Seite: die stärkste Stufe samt Nachbarn. */
export function biggestCluster(levels: LiquidationLevel[], side: 'longUsd' | 'shortUsd'): { from: number; to: number; usd: number } | null {
  let best: { from: number; to: number; usd: number } | null = null;
  for (const l of levels) {
    const near = levels.filter((n) => n[side] > 0 && Math.abs(n.from - l.from) <= (l.to - l.from) * 1.5);
    const usd = near.reduce((sum, n) => sum + n[side], 0);
    if (l[side] > 0 && (!best || usd > best.usd)) best = { from: Math.min(...near.map((n) => n.from)), to: Math.max(...near.map((n) => n.to)), usd };
  }
  return best;
}

export function liquidationReading(v: LiquidationView): string {
  const part = (side: 'longUsd' | 'shortUsd', place: string) => {
    const c = biggestCluster(v.levels, side);
    if (!c) return null;
    const middle = (c.from + c.to) / 2;
    return `${place} um ${formatUsd(middle >= 1000 ? Math.round(middle / 100) * 100 : middle)} (rund ${formatUsdShort(c.usd)})`;
  };
  const parts = [part('longUsd', 'unter dem Kurs'), part('shortUsd', 'über dem Kurs')].filter((p) => p !== null);
  return parts.length ? `Größte Ansammlung ${parts.join(' und ')}.` : 'Keine nennenswerten Ansammlungen.';
}
