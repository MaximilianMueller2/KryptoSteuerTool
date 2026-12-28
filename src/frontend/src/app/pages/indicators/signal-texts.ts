import type { ClassId } from '../../core/navigation/areas';
import { SignalHalf, SignalRecord, SignalVerdict } from '../../core/api/indicator-api';
import { formatNumber } from '../../core/charts/scales';

export const VERDICTS: Record<SignalVerdict, { label: string; icon: string; tone: 'good' | 'mixed' | 'none' }> = {
  Helped: { label: 'Half in beiden Zeiträumen', icon: 'check_circle', tone: 'good' },
  Mixed: { label: 'Uneinheitlich', icon: 'contrast', tone: 'mixed' },
  Useless: { label: 'Half nicht', icon: 'do_not_disturb_on', tone: 'none' },
  Thin: { label: 'Zu wenig Geschichte', icon: 'hourglass_empty', tone: 'none' },
};
const ORDER: SignalVerdict[] = ['Helped', 'Mixed', 'Useless', 'Thin'];

/** Werte einer Klasse im Dativ: „in 14 von 14 Aktienmärkten“. */
const MANY: Record<ClassId, string> = { crypto: 'Coins', stocks: 'Aktienmärkten', commodities: 'Rohstoffen' };

const NAMES: Record<string, (level: string, kind: ClassId) => string> = {
  'week-rsi-low': (l) => `Wochen-RSI unter ${l}`,
  'week-rsi-high': (l) => `Wochen-RSI über ${l}`,
  'mayer-low': (l) => `Mayer Multiple unter ${l}`,
  'mayer-high': (l) => `Mayer Multiple über ${l}`,
  'deep-drawdown': (l) => `Mehr als ${l} % unter dem Jahreshoch`,
  'near-high': (l) => `Höchstens ${l} % unter dem Jahreshoch`,
  'below-200w': () => 'Unter dem 200-Week MA',
  'above-200': () => 'Über dem 200-Day MA',
  'golden-cross': () => 'Golden Cross (50-Day MA über 200-Day MA)',
  'rsi-low': (l) => `RSI unter ${l}`,
  'rsi-high': (l) => `RSI über ${l}`,
  'macd-up': () => 'MACD über der Signallinie',
  'band-low': () => 'Unter den Bollinger Bands',
  'band-high': () => 'Über den Bollinger Bands',
  'momentum-up': () => 'Plus in zwölf Monaten',
  'relative-up': (_, kind) => (kind === 'crypto' ? 'Stärker als Bitcoin' : 'Stärker als der ganze Markt'),
  'above-10m': () => 'Über dem Schnitt von zehn Monaten',
};

/** Name eines Signals mit seiner Schwelle. */
export function signalName(r: SignalRecord, kind: ClassId): string {
  const level = Math.abs(r.level ?? 0);
  return NAMES[r.id]?.(formatNumber(level, level % 1 ? 1 : 0), kind) ?? r.id;
}

/** Wofür das Signal üblicherweise gehalten wird. */
export const usualReading = (r: SignalRecord): string => (r.up ? 'gilt als gutes Zeichen' : 'gilt als Warnung');

/** Art des Signals in einem Wort. */
export const signalKind = (r: SignalRecord): string => (r.up ? 'Kaufsignal' : 'Warnung');

/** Um so viel Prozent stand der Kurs ein Jahr später höher als nach einem beliebigen Tag. */
export const gainPercent = (h: SignalHalf): number => (Math.exp(h.gain / 100) - 1) * 100;

/** Werte, bei denen es lief wie erhofft: nach guten Zeichen besser, nach Warnungen schlechter. */
export const hits = (r: SignalRecord, h: SignalHalf): number => (r.up ? h.better : h.markets - h.better);

/** Beleg für einen Zeitraum in einem Satz. */
export function evidence(r: SignalRecord, h: SignalHalf, kind: ClassId): string {
  if (!h.markets) return `${h.from} bis ${h.to}: kam nicht oft genug vor.`;
  const gain = gainPercent(h);
  return `${h.from} bis ${h.to}: In ${hits(r, h)} von ${h.markets} ${MANY[kind]} lief das folgende Jahr ${r.up ? 'besser' : 'schlechter'} als ein beliebiges. Im Mittel stand der Kurs danach ${formatNumber(Math.abs(gain), Math.abs(gain) < 10 ? 1 : 0)} % ${gain >= 0 ? 'höher' : 'niedriger'} als sonst.`;
}

/** Die verlässlichsten zuerst. */
export const byVerdict = (records: readonly SignalRecord[]): SignalRecord[] => [...records].sort((a, b) => ORDER.indexOf(a.verdict) - ORDER.indexOf(b.verdict));
