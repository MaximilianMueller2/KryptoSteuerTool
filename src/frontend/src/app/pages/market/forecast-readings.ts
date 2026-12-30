import { AccuracyGrade, DriverId, ModelId, OutlookComparison, OutlookHorizon } from '../../core/api/forecast-api';
import { formatNumber, formatPrice } from '../../core/charts/scales';

/** Deutungen der Prognose-Seite in Worten. Reine Funktionen. */

/** Anteil von 0 bis 1 ohne falsche Gewissheit an den Rändern. */
export function chance(share: number): string {
  if (share < 0.01) return 'unter 1 %';
  if (share > 0.99) return 'über 99 %';
  return `${formatNumber(share * 100)} %`;
}

/** Für das Ende eines Zeitraums: Mehr Gewissheit geben vier Zyklen nicht her. */
export const longChance = (share: number): string => (share > 0.9 ? 'über 90\u00a0%' : share < 0.1 ? 'unter 10\u00a0%' : chance(share));

/** Wie genau die Prognose für einen Coin ist, `of` von 4. */
export const GRADES: Record<AccuracyGrade, { name: string; of: number }> = {
  Best: { name: 'Am höchsten', of: 4 }, Good: { name: 'Hoch', of: 3 }, Fair: { name: 'Mittel', of: 2 }, Rough: { name: 'Gering', of: 1 },
};

/** Übliche Abweichung nach drei Monaten in Worten. */
export function typicalReading(horizons: OutlookHorizon[]): string {
  const typical = horizons.find((h) => h.days === 90)?.typical;
  return typical ? `Nach 3 Monaten lag die Mitte früher meist höchstens ${formatNumber(typical * 100)}\u00a0% daneben` : 'Für eine Rückrechnung fehlen Kurse';
}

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

/** Unter schmalen Säulen: „3 Mon.“, „1 Jahr“. */
export const shortHorizon = (days: number): string => horizonName(days, false).replace(/Monate?/, 'Mon.');

/** Veränderung gegenüber einem Kurs, gerundet: „+254 %“, „±0 %“. */
export function move(price: number, from: number): string {
  const percent = Math.round((price / from - 1) * 100);
  return `${percent > 0 ? '+' : percent < 0 ? '−' : '±'}${formatNumber(Math.abs(percent))}\u00a0%`;
}

export const MODELS: Record<ModelId, { name: string; about: string }> = {
  ai: { name: 'Mit KI', about: '„Beides“ plus Korrektur der KI; sie zählt höchstens zur Hälfte und jeden Tag weniger.' },
  mix: { name: 'Beides', about: 'Halb Vierjahreszyklus, halb Einflüsse. Traf im Rückblick am besten.' },
  cycle: { name: 'Nur Zyklus', about: 'So sähe es aus, wenn sich der Vierjahreszyklus fortsetzt.' },
  lead: { name: 'Mit Bitcoin', about: 'Folgt der Bitcoin-Prognose samt Zyklus und zermürbenden Phasen, so stark wie bisher. Traf im Rückblick am besten.' },
  walk: { name: 'Ohne Zyklus', about: 'Nur übliche Schwankung und Einflüsse, ohne feste Zeiten für Hoch und Tief.' },
};

/** Einflüsse, die in die Spannen eingehen. Fachbegriffe englisch, Erklärung deutsch. */
export const DRIVERS: Record<DriverId, { name: string; about: string }> = {
  valuation: { name: 'Valuation', about: 'Wie günstig Bitcoin ist: gegenüber 200-Week MA, MVRV und langfristigem Wachstum.' },
  trend: { name: 'Trend & Moving Averages', about: 'Kurs zum 50-Day MA, Golden oder Death Cross und die letzten 90 Tage.' },
  money: { name: 'Fed & Money', about: 'Leitzins, Fed Balance Sheet, Liquidität, Dollar, Realzins, Inflation und M2.' },
  risk: { name: 'Stocks & Economy', about: 'Nasdaq, VIX, Konjunktur, Arbeitsmarkt und Rezessionsrisiko.' },
  investors: { name: 'Whales & Retail', about: 'Ob große und kleine Adressen Bitcoin aufstocken und neue hinzukommen.' },
  attention: { name: 'Public Attention', about: 'Wie viele Menschen sich gerade über Bitcoin informieren.' },
  mood: { name: 'Fear & Greed', about: 'Stimmung der Anleger laut alternative.me: große Angst oder große Gier.' },
  news: { name: 'News', about: 'Ob in den letzten sieben Tagen gute oder schlechte Meldungen überwogen.' },
  signals: { name: 'Bottom & Top Signals', about: 'Wie viele der klaren Boden- und Top-Signale gerade anliegen.' },
  halving: { name: 'Halving Cycle', about: 'Wie viel Zeit seit dem letzten Halving vergangen ist.' },
  ai: { name: 'AI Correction', about: 'Was die KI wegen aktueller Ereignisse verändert hat.' },
  lead: { name: 'Bitcoin Forecast', about: 'Die Prognose für Bitcoin samt Vierjahreszyklus. Die meisten Coins steigen und fallen mit ihm.' },
  bitcoin: { name: 'Bitcoin Valuation', about: 'Wie günstig Bitcoin ist. Andere Coins folgten dem meist.' },
};

/** Stand eines Einflusses in einem Wort; ohne feste Richtung keins. */
export function driverState(score: number | null): { name: string; tone: 'good' | 'neutral' | 'bad' } | null {
  if (score === null) return null;
  return score >= 0.5 ? { name: 'bullish', tone: 'good' } : score <= -0.5 ? { name: 'bearish', tone: 'bad' } : { name: 'neutral', tone: 'neutral' };
}

/** „47.300 – 54.400 $“; die Einheit steht nur einmal. */
export const priceSpan = (low: number, high: number): string => `${roughUsd(low).replace(/\s\$$/, '')} – ${roughUsd(high)}`;

/** Zusammenfassung einer Spanne in einem Satz. */
export const rangeReading = (h: OutlookHorizon, inner: [number, number]): string => `In ${horizonName(h.days)} am ehesten ${priceSpan(...inner)}. Chance auf mehr als heute: ${longChance(h.upShare)}.`;

/** Um wie viel kleiner der Fehler einer Rechnung war als der einer Rechnung nur aus der bisherigen Schwankung, im Mittel der geprüften Zeiträume. */
export const gain = (c: OutlookComparison, id: 'mix' | 'walk'): number => 1 - c[id].reduce((sum, v, i) => sum + v / c.plain[i], 0) / c.plain.length;

/** „1 Phase“, „3 Phasen“. */
export const phases = (count: number): string => (count === 1 ? '1 Phase' : `${count} Phasen`);

/** Wie eine Prognose Kurse nennt: bei Coins in US-Dollar, bei Rohstoffen in Euro, bei Fonds ohne eigenen Preis als Abstand zu heute. */
export interface Amounts {
  price(value: number): string;
  span(low: number, high: number): string;
  /** Kursbereich einer Zone, ohne `from` nach unten offen. */
  zone(from: number | null, to: number): string;
  /** Kurs, von dem aus gerechnet wird; leer, wenn er als Zahl nichts sagt. */
  now: string;
  /** Hinweis, worauf sich die Zahlen beziehen. */
  note: string;
}

/** Kursbereich einer Zone: „unter 39.300 $“, „41.400 – 45.300 $“. */
export const zoneName = (from: number | null, to: number): string => (from === null ? `unter ${roughUsd(to)}` : priceSpan(from, to));

export const usdAmounts = (now: number): Amounts => ({ price: roughUsd, span: priceSpan, zone: zoneName, now: roughUsd(now), note: '' });
