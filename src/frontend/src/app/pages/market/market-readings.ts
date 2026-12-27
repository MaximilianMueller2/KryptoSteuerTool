import { Evidence, MarketArea, MarketSignal, SeriesView } from '../../core/api/market-api';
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

/** Mittel über so viele Tage; Lücken zählen nicht mit. */
export function average(values: (number | null)[], days: number): (number | null)[] {
  let [sum, count] = [0, 0];
  return values.map((v, i) => {
    if (v !== null) { sum += v; count++; }
    const old = i >= days ? values[i - days] : null;
    if (old !== null) { sum -= old; count--; }
    return v === null || i < days - 1 || count === 0 ? null : sum / count;
  });
}

/** Veränderung in Prozent gegenüber dem Wert vor so vielen Tagen. */
export const growth = (values: (number | null)[], days: number): (number | null)[] => values.map((v, i) => (v === null || i < days || !values[i - days] ? null : (v / values[i - days]! - 1) * 100));

/** Rechnet so um, dass der Wert am Tag `base` 100 beträgt. */
export function indexed(values: (number | null)[], base: number): (number | null)[] {
  const from = values[base];
  return from ? values.map((v) => (v === null ? null : (v / from) * 100)) : [];
}

/** Mittlere Lage der Aussagen von -1 bis 1; `null`, wenn keine davon eine Richtung hat. */
export function score(signals: MarketSignal[]): number | null {
  const positions = signals.flatMap((s) => (s.scale ? [s.scale.position] : []));
  return positions.length ? positions.reduce((a, b) => a + b, 0) / positions.length : null;
}

/** Gesamtlage: Jeder Bereich zählt gleich viel, egal wie viele Kennzahlen er hat. */
export function overall(signals: MarketSignal[]): number | null {
  const areas = AREAS.flatMap((a) => score(signals.filter((s) => s.area === a.id)) ?? []);
  return areas.length ? areas.reduce((a, b) => a + b, 0) / areas.length : null;
}

export function verdict(value: number): { word: string; tone: 'good' | 'neutral' | 'bad' } {
  if (Math.abs(value) < 0.15) return { word: 'gemischt', tone: 'neutral' };
  return { word: `${Math.abs(value) < 0.5 ? 'eher ' : ''}${value > 0 ? 'bullish' : 'bearish'}`, tone: value > 0 ? 'good' : 'bad' };
}

export const TONES = {
  good: { icon: 'arrow_upward', word: 'bullish' },
  neutral: { icon: 'remove', word: 'neutral' },
  bad: { icon: 'arrow_downward', word: 'bearish' },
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

/** Was gerade am stärksten hilft und bremst, höchstens drei Kennzahlen je Seite. */
export function drivers(signals: MarketSignal[]): { helps: string[]; hurts: string[] } {
  const sorted = signals.filter((s) => s.tone).sort((a, b) => Math.abs(b.scale!.position) - Math.abs(a.scale!.position));
  const names = (tone: number) => sorted.filter((s) => s.tone === tone).slice(0, 3).map((s) => s.name);
  return { helps: names(1), hurts: names(-1) };
}
