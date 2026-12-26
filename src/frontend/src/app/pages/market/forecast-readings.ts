import { OutlookLevel, PatternKind, PatternStats, WaveCount } from '../../core/api/forecast-api';
import { formatNumber, formatUsd } from '../../core/charts/scales';

/** Deutungen der Prognose-Seite in Worten. Reine Funktionen. */

/** Anteil von 0 bis 1 ohne falsche Gewissheit an den Rändern. */
export function chance(share: number): string {
  if (share < 0.01) return 'unter 1 %';
  if (share > 0.99) return 'über 99 %';
  return `${formatNumber(share * 100)} %`;
}

/** Drei gültige Stellen: Eine Prognose auf den Dollar genau gäbe es nicht. */
export function roughUsd(value: number): string {
  const step = 10 ** Math.max(0, Math.floor(Math.log10(Math.abs(value) || 1)) - 2);
  return formatUsd(Math.round(value / step) * step).replace(' ', '\u00a0');
}

export const horizonName = (days: number): string => (days === 365 ? '1 Jahr' : `${days} Tagen`);

export function levelName(level: OutlookLevel): string {
  const fixed: Record<string, string> = { '2': 'doppelt so hoch', '0.5': 'halbiert' };
  if (fixed[level.factor]) return fixed[level.factor];
  return [1.5, 1.25, 0.75].includes(level.factor) ? `${level.factor > 1 ? '+' : '−'}${formatNumber(Math.abs(level.factor - 1) * 100)} %` : 'bisheriges Hoch';
}

const WAVES = { Third: 'Welle 3', Fifth: 'Welle 5', Correction: 'die Gegenbewegung nach fünf Wellen' } as const;

export function waveReading(wave: WaveCount): string {
  return `Nach dieser Zählung läuft gerade ${WAVES[wave.setup]} ${wave.up ? 'aufwärts' : 'abwärts'}, mit ${roughUsd(wave.target)} als Ziel. ${wave.up ? 'Fällt der Kurs unter' : 'Steigt der Kurs über'} ${roughUsd(wave.limit)}, war die Zählung falsch.`;
}

export function waveRecord(wave: WaveCount): string {
  if (wave.cases === 0) return 'Eine solche Lage gab es seit 2013 noch nicht. Wie verlässlich sie ist, lässt sich deshalb nicht sagen.';
  const few = wave.cases < 30 ? ' Bei so wenigen Fällen kann das auch Glück gewesen sein.' : '';
  return `Seit 2013 erreichte der Kurs in ${wave.hits} von ${wave.cases} solchen Lagen zuerst das Ziel. Bei reinem Zufall wären es etwa ${formatNumber(wave.chance * wave.cases)} gewesen.${few}`;
}

export const PATTERNS: Record<PatternKind, { name: string; about: string }> = {
  DoubleTop: { name: 'Doppeltop', about: 'Zwei etwa gleich hohe Hochs; der Kurs fällt danach unter das Tief dazwischen.' },
  DoubleBottom: { name: 'Doppelboden', about: 'Zwei etwa gleich tiefe Tiefs; der Kurs steigt danach über das Hoch dazwischen.' },
  HeadAndShoulders: { name: 'Schulter-Kopf-Schulter', about: 'Drei Hochs, das mittlere am höchsten; der Kurs fällt danach unter die Tiefs dazwischen.' },
  InverseHeadAndShoulders: { name: 'Umgekehrte Schulter-Kopf-Schulter', about: 'Drei Tiefs, das mittlere am tiefsten; der Kurs steigt danach über die Hochs dazwischen.' },
  AscendingTriangle: { name: 'Steigendes Dreieck', about: 'Gleich hohe Hochs und steigende Tiefs; es zählt die Richtung des Ausbruchs.' },
  DescendingTriangle: { name: 'Fallendes Dreieck', about: 'Gleich tiefe Tiefs und fallende Hochs; es zählt die Richtung des Ausbruchs.' },
  SymmetricTriangle: { name: 'Symmetrisches Dreieck', about: 'Fallende Hochs und steigende Tiefs laufen zusammen; es zählt die Richtung des Ausbruchs.' },
  GoldenCross: { name: 'Golden Cross', about: 'Der Durchschnitt der letzten 50 Tage steigt über den der letzten 200 Tage.' },
  DeathCross: { name: 'Death Cross', about: 'Der Durchschnitt der letzten 50 Tage fällt unter den der letzten 200 Tage.' },
};

/** Deutlich besser als der Zufall: weniger als 5 % Wahrscheinlichkeit, dass es Glück war (Normalnäherung), und mindestens zehn Fälle. */
export function beatsChance(p: PatternStats): boolean {
  return p.cases >= 10 && (p.right / p.cases - p.usual) / Math.sqrt((p.usual * (1 - p.usual)) / p.cases) > 1.645;
}

export function patternSummary(patterns: PatternStats[]): string {
  const good = [...new Set(patterns.filter(beatsChance).map((p) => PATTERNS[p.kind].name))];
  return good.length === 0 ? 'Keines dieser Muster war bei Bitcoin bisher deutlich besser als der Zufall.' : `Deutlich besser als der Zufall waren bei Bitcoin bisher nur: ${good.join(', ')}.`;
}
