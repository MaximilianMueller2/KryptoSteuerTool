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
  'buffett-high': (l) => `Buffett Indicator höher als an ${l} % der Zeit davor`,
  'cape-high': (l) => `CAPE höher als an ${l} % der Zeit davor`,
  'premium-low': (l) => `Equity Risk Premium unter den tiefsten ${l} % der Zeit davor`,
  'dividend-high': (l) => `Dividend Yield höher als an ${l} % der Zeit davor`,
  'vix-high': (l) => `VIX über ${l}`,
  'vix-low': (l) => `VIX unter ${l}`,
  'spread-jump': (l) => `Credit Spread in sechs Monaten um mehr als ${l} Punkte gestiegen`,
  'mood-fear': (l) => `Sentiment unter ${l} (Angst)`,
  'mood-greed': (l) => `Sentiment über ${l} (Gier)`,
  'curve-inverted': () => 'Yield Curve unter null',
  'yields-falling': () => 'Zehnjahreszins niedriger als vor sechs Monaten',
  'rates-falling': () => 'Kurzfristiger Zins deutlich niedriger als vor einem Jahr',
  'inflation-high': (l) => `Inflation über ${l} %`,
  sahm: (l) => `Sahm Rule ab ${l}`,
  'real-low': () => 'Real Price unter dem Zehnjahresschnitt',
  'real-deep': (l) => `Real Price mehr als ${l} % unter dem Zehnjahresschnitt`,
  'real-high': (l) => `Real Price mehr als ${l} % über dem Zehnjahresschnitt`,
  'cot-low': (l) => `COT Index unter ${l}`,
  'cot-high': (l) => `COT Index über ${l}`,
  'real-yield-falling': () => 'Real Yield niedriger als vor sechs Monaten',
  'dollar-falling': () => 'US-Dollar schwächer als vor sechs Monaten',
  'inflation-rising': () => 'Inflation höher als vor einem Jahr',
};

/** Name eines Signals mit seiner Schwelle. */
export function signalName(r: SignalRecord, kind: ClassId): string {
  const level = Math.abs(r.level ?? 0);
  return NAMES[r.id]?.(formatNumber(level, level % 1 ? 1 : 0), kind) ?? r.id;
}

/** Wofür das Signal üblicherweise gehalten wird. */
export const usualReading = (r: SignalRecord): string => (r.up ? 'gilt als gutes Zeichen' : 'gilt als Warnung');

/** Art des Signals in einem Wort. */
export const signalKind = (r: SignalRecord): string => (r.up ? 'Positives Signal' : 'Warnung');

/** Um so viel Prozent stand der Kurs ein Jahr später höher als nach einem beliebigen Tag. */
export const gainPercent = (h: SignalHalf): number => (Math.exp(h.gain / 100) - 1) * 100;

/** Werte, bei denen es lief wie erhofft: nach guten Zeichen besser, nach Warnungen schlechter. */
export const hits = (r: SignalRecord, h: SignalHalf): number => (r.up ? h.better : h.markets - h.better);

/** Beleg für einen Zeitraum in einem Satz. */
export function evidence(r: SignalRecord, h: SignalHalf, kind: ClassId): string {
  if (!h.markets) return `${h.from} bis ${h.to}: kam nicht oft genug vor.`;
  const gain = gainPercent(h);
  return `${h.from} bis ${h.to}: In ${hits(r, h)} von ${h.markets} ${MANY[kind]} lief das folgende Jahr ${r.up ? 'besser' : 'schlechter'} als ein beliebiges. Im Mittel stand der Kurs danach ${formatNumber(Math.abs(gain), Math.abs(gain) < 10 ? 1 : 0)} % ${gain >= 0 ? 'höher' : 'niedriger'} als sonst. Das sind ${h.cases === 1 ? 'nur ein getrenntes Folgejahr' : `${h.cases} getrennte Folgejahre`}.`;
}

/** Beim gezeigten Wert selbst kam es in beiden Zeiträumen andersherum. */
export const against = (r: SignalRecord): boolean => !!r.own && [r.own.first, r.own.second].every((g) => g !== null && (r.up ? g < 0 : g > 0));

/** Beleg für den gezeigten Wert allein; `null`, wenn das Signal dort nie oft genug vorkam. */
export function ownEvidence(r: SignalRecord): string | null {
  if (!r.own || (r.own.first === null && r.own.second === null)) return null;
  const part = (g: number | null) => { const p = g === null ? null : (Math.exp(g / 100) - 1) * 100; return p === null ? 'zu selten' : `${formatNumber(Math.abs(p), 1)} % ${p >= 0 ? 'höher' : 'niedriger'}`; };
  return `Nur ${r.own.name}: im ersten Zeitraum danach ${part(r.own.first)}, im zweiten ${part(r.own.second)} als sonst.`;
}

/** Die verlässlichsten zuerst. */
export const byVerdict = (records: readonly SignalRecord[]): SignalRecord[] => [...records].sort((a, b) => ORDER.indexOf(a.verdict) - ORDER.indexOf(b.verdict));
