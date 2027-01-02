import { BitcoinView } from '../../core/api/bitcoin-api';
import { daysBetween, formatNumber, formatPercent, formatUsd, formatDay, addDays } from '../../core/charts/scales';
import { signOf } from '../../core/german';
import { allTimeHigh, balancedPosition, cycleYears, fearLabel, lastIndex, lastPrice, rainbowBand, strengthLabel, today } from './bitcoin-readings';
import { balancePhases } from './fed-readings';

export type Tone = 'good' | 'bad' | 'neutral';
/** Ein Indikator in einer Zeile. `meter`: 0 ist kalt, 100 überhitzt. */
export interface Glance { name: string; value: string; note?: string; meter?: number; arrow?: 'up' | 'down' | 'flat'; tone?: Tone }
/** Alles, was eine Ansicht zeigt, auf eine Karte gekürzt. */
export interface GlanceGroup { id: string; rows: Glance[] }

const signed = (v: number, digits = 1): string => `${signOf(v, digits)}${formatPercent(Math.abs(v), digits)}`;

function cycle(v: BitcoinView): Glance[] {
  const ath = allTimeHigh(v);
  const halving = v.halvings[v.halvings.length - 1];
  return [
    { name: 'Abstand zum Höchststand', value: ath.drop > -0.05 ? 'am Höchststand' : signed(ath.drop), note: `${formatUsd(ath.price)} am ${formatDay(ath.index === lastIndex(v) ? today(v) : addDays(v.start!, ath.index))}` },
    { name: 'Tage seit dem Halving', value: formatNumber(daysBetween(halving, today(v))), note: `nächstes etwa ${v.theory.nextHalving.slice(0, 4)}` },
  ];
}

function valuation(v: BitcoinView): Glance[] {
  const rows: Glance[] = [];
  const band = rainbowBand(v, lastIndex(v));
  if (band && v.rainbowPosition !== null) rows.push({ name: 'Rainbow Chart', value: band, meter: v.rainbowPosition * 100 });
  const balanced = balancedPosition(v);
  if (balanced) rows.push({ name: 'Balanced Price', value: `${formatNumber(balanced.times, 2)}-fach`, meter: balanced.cheaper });
  const year2 = v.lines.year2[lastIndex(v)];
  if (year2 && typeof v.gauge?.twoYear === 'number') rows.push({ name: '2-Year MA Multiplier', value: `${formatNumber(lastPrice(v) / year2, 2)}-fach`, meter: v.gauge.twoYear });
  return rows;
}

function trend(v: BitcoinView): Glance[] {
  const [price, end] = [lastPrice(v), lastIndex(v)];
  const at = (line: (number | null)[]) => line[end] ?? null;
  const rows: Glance[] = [];
  for (const [name, line] of [['50-Day MA', v.lines.day50], ['200-Day MA', v.lines.day200], ['200-Week MA', v.lines.week200]] as const) {
    const now = at(line);
    if (now) rows.push({ name, value: signed((price / now - 1) * 100), arrow: price >= now ? 'up' : 'down', tone: price >= now ? 'good' : 'bad' });
  }
  const band = [at(v.lines.week20), at(v.lines.week21)].filter((x): x is number => !!x);
  if (band.length === 2) {
    const place = price > Math.max(...band) ? 1 : price < Math.min(...band) ? -1 : 0;
    rows.push({ name: 'Bull Market Support Band', value: ['darunter', 'darin', 'darüber'][place + 1], arrow: (['down', 'flat', 'up'] as const)[place + 1], tone: (['bad', 'neutral', 'good'] as const)[place + 1] });
  }
  const strength = at(v.lines.strength);
  if (strength !== null) rows.push({ name: 'Richtung', value: strengthLabel(strength), arrow: strength > 0.25 ? 'up' : strength < -0.25 ? 'down' : 'flat', tone: strength > 0.25 ? 'good' : strength < -0.25 ? 'bad' : 'neutral' });
  const [fast, slow] = [at(v.lines.pi111), at(v.lines.pi350x2)];
  if (fast && slow) rows.push({ name: 'Pi Cycle Top', value: fast >= slow ? 'Top-Signal' : 'kein Signal', meter: Math.min(100, (fast / slow) * 100) });
  return rows;
}

function sentiment(v: BitcoinView): Glance[] {
  const rows: Glance[] = [];
  const fear = v.fearGreed[v.fearGreed.length - 1];
  if (fear) rows.push({ name: 'Fear & Greed (alternative.me)', value: `${formatNumber(fear.value)} · ${fearLabel(fear.value)}`, meter: fear.value });
  const now = v.fedRate[v.fedRate.length - 1];
  if (now) {
    const before = v.fedRate.filter((r) => r.value !== now.value).at(-1);
    const move = before ? Math.sign(now.value - before.value) : 0;
    rows.push({ name: 'Fed Funds Rate', value: formatPercent(now.value, 2), note: move ? `zuletzt ${move > 0 ? 'erhöht' : 'gesenkt'}` : undefined, arrow: move > 0 ? 'up' : move < 0 ? 'down' : 'flat', tone: move > 0 ? 'bad' : move < 0 ? 'good' : 'neutral' });
  }
  const phase = balancePhases(v).at(-1);
  if (phase) rows.push({ name: 'Fed Balance Sheet', ...({ grow: { value: 'wächst', arrow: 'up', tone: 'good' }, hold: { value: 'gleich', arrow: 'flat', tone: 'neutral' }, shrink: { value: 'schrumpft', arrow: 'down', tone: 'bad' } } as const)[phase.move] });
  return rows;
}

/** Jeder Indikator in einer Zeile, geordnet nach den Ansichten der Seite. */
export const glances = (v: BitcoinView): GlanceGroup[] =>
  [{ id: 'zyklus', rows: cycle(v) }, { id: 'bewertung', rows: valuation(v) }, { id: 'trend', rows: trend(v) }, { id: 'stimmung', rows: sentiment(v) }];

/** Die vier Jahre des Zyklus in ihrer Reihenfolge ab dem Halving. */
export function cyclePhases(v: BitcoinView): { name: string; current: boolean }[] {
  const [top, bear, recovery, halving] = cycleYears(v).map((y, i) => ({ name: ['Hoch', 'Abstieg', 'Erholung', 'Halving'][i], current: y.current }));
  return [halving, top, bear, recovery];
}
