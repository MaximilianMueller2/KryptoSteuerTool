import { AppModelId, DriverId, ModelId, OutlookComparison, OutlookHorizon, WaveCount } from '../../core/api/forecast-api';
import { formatNumber, formatPrice } from '../../core/charts/scales';

/** Deutungen der Prognose-Seite in Worten. Reine Funktionen. */

/** Anteil von 0 bis 1 ohne falsche Gewissheit an den Rändern. */
export function chance(share: number): string {
  if (share < 0.01) return 'unter 1 %';
  if (share > 0.99) return 'über 99 %';
  return `${formatNumber(share * 100)} %`;
}

/** Für das Ende eines Zeitraums: Mehr Gewissheit geben vier Zyklen nicht her. */
export const longChance = (share: number): string => (share > 0.95 ? 'über 95\u00a0%' : share < 0.05 ? 'unter 5\u00a0%' : chance(share));

/** Drei gültige Stellen: Eine Prognose auf den Dollar genau gäbe es nicht. */
export function roughUsd(value: number): string {
  const step = 10 ** (Math.floor(Math.log10(Math.abs(value) || 1)) - 2);
  return formatPrice(Math.round(value / step) * step);
}

/** Zeitraum mit und ohne Beugung: „in 7 Tagen“, „in 3 Monaten“, „3 Monate“. */
export function horizonName(days: number, dative = true): string {
  if (days < 365 && days % 30 === 0) return days === 30 ? '1 Monat' : `${days / 30} Monate${dative ? 'n' : ''}`;
  if (days < 365) return `${days} Tage${dative ? 'n' : ''}`;
  const years = Math.round(days / 365);
  return years === 1 ? '1 Jahr' : `${years} Jahre${dative ? 'n' : ''}`;
}

/** Veränderung gegenüber einem Kurs, gerundet: „+254 %“. */
export const move = (price: number, from: number): string => `${price >= from ? '+' : '−'}${formatNumber(Math.abs(price / from - 1) * 100)}\u00a0%`;

export const MODELS: Record<ModelId, { name: string; about: string }> = {
  ai: { name: 'Mit KI', about: 'Die Rechnung „Beides“, dazu die Korrektur der KI wegen aktueller Ereignisse. Sie zählt höchstens zur Hälfte und jeden Tag weniger.' },
  mix: { name: 'Beides', about: 'Eine Hälfte der Verläufe folgt dem Vierjahreszyklus, die andere den Einflüssen auf den Kurs. Diese Mischung lag im Rückblick am nächsten am späteren Kurs.' },
  cycle: { name: 'Nur Zyklus', about: 'Alle Verläufe folgen dem Vierjahreszyklus. So sähe es aus, wenn sich das Muster fortsetzt.' },
  walk: { name: 'Ohne Zyklus', about: 'Nur die übliche Schwankung und die Einflüsse auf den Kurs, ohne Hoch und Tief zu festen Zeiten.' },
};

/** Einflüsse, die in die Spannen eingehen. Fachbegriffe englisch, Erklärung deutsch. */
export const DRIVERS: Record<DriverId, { name: string; about: string }> = {
  valuation: { name: 'Valuation', about: 'Wie günstig Bitcoin ist: gegenüber 200-Week MA, MVRV und langfristigem Wachstum.' },
  trend: { name: 'Trend & Moving Averages', about: 'Kurs zum 50-Day MA, Golden oder Death Cross und die letzten 90 Tage.' },
  money: { name: 'Fed & Money', about: 'Leitzins, Fed Balance Sheet, Liquidität, Dollar, Realzins, Inflation und M2.' },
  risk: { name: 'Stocks & Economy', about: 'Nasdaq, VIX, Konjunktur, Arbeitsmarkt und Rezessionsrisiko.' },
  investors: { name: 'Whales & Retail', about: 'Ob große und kleine Adressen Bitcoin aufstocken und neue hinzukommen.' },
  attention: { name: 'Public Attention', about: 'Wie viele Menschen sich gerade über Bitcoin informieren.' },
  mood: { name: 'Fear & Greed', about: 'Große Angst gilt als Kaufgelegenheit, große Gier als Warnzeichen.' },
  signals: { name: 'Bottom & Top Signals', about: 'Wie viele der klaren Boden- und Top-Signale gerade anliegen.' },
  halving: { name: 'Halving Cycle', about: 'Wie viel Zeit seit dem letzten Halving vergangen ist.' },
  ai: { name: 'AI Correction', about: 'Was die KI wegen aktueller Ereignisse verändert hat.' },
  bitcoin: { name: 'Bitcoin Valuation', about: 'Wie günstig Bitcoin ist. Andere Coins folgten dem meist.' },
};

/** Stand eines Einflusses in einem Wort; ohne feste Richtung keins. */
export function driverState(score: number | null): { name: string; tone: 'good' | 'neutral' | 'bad' } | null {
  if (score === null) return null;
  return score >= 0.5 ? { name: 'bullish', tone: 'good' } : score <= -0.5 ? { name: 'bearish', tone: 'bad' } : { name: 'neutral', tone: 'neutral' };
}

/** Zusammenfassung einer Spanne in einem Satz. */
export function rangeReading(h: OutlookHorizon, inner: [number, number], outer: [number, number]): string {
  const span = ([low, high]: [number, number]) => `zwischen ${roughUsd(low)} und ${roughUsd(high)}`;
  return `In ${horizonName(h.days)} steht der Kurs am ehesten ${span(inner)} (50\u00a0%), mit 80\u00a0% Wahrscheinlichkeit ${span(outer)}. Die Chance auf einen höheren Kurs als heute beträgt ${longChance(h.upShare)}.`;
}

/** Um wie viel kleiner der Fehler einer Rechnung war als der einer Rechnung nur aus der bisherigen Schwankung, im Mittel der geprüften Zeiträume. */
export const gain = (c: OutlookComparison, id: AppModelId): number => 1 - c[id].reduce((sum, v, i) => sum + v / c.plain[i], 0) / c.plain.length;

/** „1 Phase“, „3 Phasen“. */
export const phases = (count: number): string => (count === 1 ? '1 Phase' : `${count} Phasen`);

/** Kursbereich einer Zone: „unter 39.300 $“, „41.400 $ bis 45.300 $“. */
export const zoneName = (from: number | null, to: number): string => (from === null ? `unter ${roughUsd(to)}` : `${roughUsd(from)} bis ${roughUsd(to)}`);

const WAVES = { Third: 'Welle 3', Fifth: 'Welle 5', Correction: 'die Gegenbewegung nach fünf Wellen' } as const;

export function waveReading(wave: WaveCount): string {
  return `Nach dieser Zählung läuft gerade ${WAVES[wave.setup]} ${wave.up ? 'aufwärts' : 'abwärts'}, mit ${roughUsd(wave.target)} als Ziel. ${wave.up ? 'Fällt der Kurs unter' : 'Steigt der Kurs über'} ${roughUsd(wave.limit)}, war die Zählung falsch.`;
}

/** @param since Erstes Jahr, das in die Zählung eingeht. */
export function waveRecord(wave: WaveCount, since: number): string {
  if (wave.cases === 0) return `Eine solche Lage gab es seit ${since} noch nicht. Wie verlässlich sie ist, lässt sich deshalb nicht sagen.`;
  const few = wave.cases < 30 ? ' Bei so wenigen Fällen kann das auch Glück gewesen sein.' : '';
  return `Seit ${since} erreichte der Kurs in ${wave.hits} von ${wave.cases} solchen Lagen zuerst das Ziel. Bei reinem Zufall wären es etwa ${formatNumber(wave.chance * wave.cases)} gewesen.${few}`;
}
