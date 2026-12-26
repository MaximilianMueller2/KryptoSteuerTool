import { Evidence, MarketArea, MarketSignal, MarketView, SeriesView } from '../../core/api/market-api';
import { formatPercent } from '../../core/charts/scales';

export const AREAS: { id: MarketArea; title: string; intro: string }[] = [
  { id: 'investors', title: 'Große Anleger', intro: 'Kaufen Fonds und Unternehmen, während andere verkaufen? Fonds und Firmen melden ihre Bestände. Wer auf den Börsen handelt, ist nicht öffentlich.' },
  { id: 'valuation', title: 'Bewertung und Zyklus', intro: 'Ist Bitcoin gemessen an seiner Geschichte teuer oder günstig?' },
  { id: 'mood', title: 'Stimmung', intro: 'Wie ängstlich oder gierig sind die Anleger?' },
  { id: 'money', title: 'Geld und Zinsen', intro: 'Wie viel Geld ist im Umlauf, und was kostet es? Entscheidend sind die USA.' },
  { id: 'economy', title: 'Wirtschaft', intro: 'Wo steht die US-Wirtschaft im Konjunkturzyklus?' },
  { id: 'stocks', title: 'Aktienmarkt', intro: 'Wie läuft es bei Aktien weltweit und bei den Technologiewerten?' },
  { id: 'altcoins', title: 'Altcoins', intro: 'Fließt Geld eher in Bitcoin oder in andere Coins?' },
];

/** Verteilt die Werte auf Tagesplätze. Mit `hold` gilt ein Wert bis zum nächsten, höchstens aber bis zum letzten bekannten Tag. */
export function daily(series: SeriesView | undefined, hold = true): (number | null)[] {
  if (!series || series.days.length === 0) return [];
  const result: (number | null)[] = new Array(series.days[series.days.length - 1] + 1).fill(null);
  series.days.forEach((day, i) => {
    result[day] = series.values[i];
    if (hold && i > 0) result.fill(series.values[i - 1], series.days[i - 1], day);
  });
  return result;
}

/** Veränderung gegenüber dem Wert vor so vielen Tagen. */
export const change = (values: (number | null)[], days: number): (number | null)[] =>
  values.map((v, i) => (v === null || i < days || values[i - days] === null ? null : v - values[i - days]!));

/** Veränderung in Prozent gegenüber dem Wert vor so vielen Tagen. */
export const growth = (values: (number | null)[], days: number): (number | null)[] => values.map((v, i) => (v === null || i < days || !values[i - days] ? null : (v / values[i - days]! - 1) * 100));

/** Rechnet so um, dass der Wert am Tag `base` 100 beträgt. */
export function indexed(values: (number | null)[], base: number): (number | null)[] {
  const from = values[base];
  return from ? values.map((v) => (v === null ? null : (v / from) * 100)) : [];
}

export interface ToneCount { good: number; neutral: number; bad: number }

export function countTones(signals: MarketSignal[]): ToneCount {
  return { good: signals.filter((s) => s.tone === 1).length, neutral: signals.filter((s) => s.tone === 0).length, bad: signals.filter((s) => s.tone === -1).length };
}

export const TONES = {
  good: { icon: 'arrow_upward', word: 'günstig' },
  neutral: { icon: 'remove', word: 'neutral' },
  bad: { icon: 'arrow_downward', word: 'ungünstig' },
  info: { icon: 'info', word: 'zur Einordnung' },
} as const;

export const toneOf = (tone: MarketSignal['tone']): keyof typeof TONES => (tone === null ? 'info' : tone > 0 ? 'good' : tone < 0 ? 'bad' : 'neutral');

/** Ab dieser Abweichung vom Üblichen lohnt sich eine Aussage. */
const NOTABLE = 0.05;

/** Was die Geschichte sagt, samt Hinweis, wie belastbar das ist. */
export function evidenceText(e: Evidence): string {
  const share = (v: number) => formatPercent(v * 100, 0);
  const facts = `In ähnlicher Lage stand Bitcoin ${e.days} Tage später in ${share(e.upShare)} der Fälle höher, üblich sind ${share(e.usualShare)}.`;
  const difference = e.upShare - e.usualShare;
  if (Math.abs(difference) < NOTABLE) return `${facts} Das macht kaum einen Unterschied.`;
  const phases = e.episodes === 1 ? 'nur eine frühere Phase' : `${e.episodes} frühere Phasen`;
  return `${facts} Grundlage: ${phases}${e.stable ? '' : '; früher und zuletzt war der Zusammenhang gegensätzlich'}.`;
}

/** Widerspricht die Geschichte der üblichen Lesart deutlich und in beiden Hälften? */
export const contradicts = (s: MarketSignal): boolean =>
  !!s.tone && !!s.evidence && s.evidence.stable && Math.abs(s.evidence.upShare - s.evidence.usualShare) >= NOTABLE && Math.sign(s.evidence.upShare - s.evidence.usualShare) !== s.tone;

export function summary(v: MarketView): string {
  const { good, neutral, bad } = countTones(v.signals);
  const total = good + neutral + bad;
  if (total === 0) return '';
  const lead = good >= bad * 1.5 && good - bad >= 3 ? 'überwiegend günstig' : bad >= good * 1.5 && bad - good >= 3 ? 'überwiegend ungünstig' : 'gemischt';
  return `Die Lage für Bitcoin ist ${lead}: ${good} von ${total} Anzeichen gelten als günstig, ${bad} als ungünstig, ${neutral} als neutral.`;
}
