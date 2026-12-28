import { CrashResult, RiskGauge, StressCase, WarningCombo, WarningLevel, WarningScore } from '../../core/api/risk-api';
import { percent } from './risk-readings';

/** Stufen des Scores; die Grenzen entsprechen `EarlyWarning.LevelOf`. */
export const WARNING: Record<WarningLevel, { word: string; css: string; icon: string }> = {
  Normal: { word: 'normal', css: 'fine', icon: 'check_circle' }, Raised: { word: 'erhöht', css: 'on', icon: 'warning' }, Critical: { word: 'kritisch', css: 'bad', icon: 'error' },
};

const NAMES: Record<string, string> = { '1961': 'Kursrutsch 1962', '1968': 'Baisse 1969/70', '1973': 'Ölkrise 1973/74', '1987': 'Schwarzer Montag 1987', '2000': 'Dotcom-Blase 2000', '2007': 'Finanzkrise 2008', '2020': 'Corona 2020' };
/** Bekannter Name eines Absturzes, sonst das Jahr. */
export const crisisName = (peak: string): string => NAMES[peak.slice(0, 4)] ?? `Absturz ab ${peak.slice(0, 4)}`;

const phases = (n: number): string => (n === 1 ? 'einer Phase' : `${n} Phasen`);

/** Wie sich der Score in drei Monaten verändert hat. */
export function trendText(w: WarningScore): string {
  if (w.earlier === null) return '';
  const [now, before] = [Math.round(w.value), Math.round(w.earlier)];
  return now === before ? `Vor drei Monaten waren es ebenfalls ${before}.` : `Vor drei Monaten waren es ${before}, der Score ist also ${now > before ? 'gestiegen' : 'gesunken'}.`;
}

/** Was den Score in Frage stellt; bleibt immer sichtbar. */
export function warningLimits(w: WarningScore): string {
  const known = w.crises.map((c) => c.moments.find((m) => m.before === 0)?.score ?? null).filter((s) => s !== null);
  const critical = w.steps.find((s) => s.level === 'Critical')!;
  const missed = known.filter((s) => s < critical.from && s < w.steps[0].to).length;
  return `Beim letzten Hoch vor ${missed} von ${known.length} Abstürzen stand der Score auf normal, auch vor Corona. Kritisch war er in ${phases(critical.phases)}, davon folgte ${critical.followed} ein Absturz.`;
}

export function comboText(c: WarningCombo): string {
  if (!c.since) return 'Dazu reichen die Daten noch nicht.';
  if (!c.phases) return `Seit ${c.since} traf das nie zusammen.`;
  const verdict = c.after! > 1.5 * c.else! ? '' : ' Zusammen warnten sie kaum besser als der Durchschnitt.';
  return `Seit ${c.since} traf das in ${phases(c.phases)} zusammen, davon folgte ${c.followed} ein Absturz. Danach kam er in ${percent(c.after!)} der Monate, sonst in ${percent(c.else!)}.${verdict}`;
}

/** Veränderung mit Vorzeichen; `null`, wenn es keinen freien Preis gab. */
export const moveText = (v: number | null): string => (v === null ? 'keine Daten' : `${Math.round(v * 100) > 0 ? '+' : Math.round(v * 100) < 0 ? '−' : ''}${Math.abs(Math.round(v * 100))} %`);

export const spanText = (months: number | null): string => (months === null ? 'noch nicht' : months < 24 ? `${months} Monate` : `${(months / 12).toLocaleString('de-DE', { maximumFractionDigits: 1 })} Jahre`);

export const worstCase = (app: CrashResult): StressCase | null => app.stress.find((s) => s.peak === null) ?? null;

/** Namen der Messwerte, die eine KI nachsieht; Kennungen wie in `RiskPrompt.Gauges`. */
export const GAUGES: Record<string, string> = {
  move: 'MOVE Index', bankcds: 'Bank CDS Spreads', sovereigncds: 'CDS auf Staaten', highyield: 'High Yield Spread', investment: 'Investment Grade Spread', putcall: 'Put/Call Ratio', forwardpe: 'Forward P/E (S&P 500)',
  concentration: 'Top 10 im S&P 500', revisions: 'Earnings Revisions', flows: 'Fondszuflüsse', hedgefunds: 'Hedgefonds', shortinterest: 'Short Interest', cet1: 'CET1 und faule Kredite', privatedefaults: 'Private Credit: Ausfälle',
  redemptions: 'Private Credit: Rückgaben und PIK', ism: 'Einkaufsmanager (ISM, Eurozone)', insolvencies: 'Unternehmensinsolvenzen', baltic: 'Baltic Dry und Fracht',
};

export const GAUGE_STATES: Record<RiskGauge['stress'], { word: string; css: string; icon: string }> = {
  calm: { word: 'ruhig', css: 'fine', icon: 'check_circle' }, raised: { word: 'erhöht', css: 'on', icon: 'warning' }, high: { word: 'hoch', css: 'bad', icon: 'error' }, unknown: { word: 'unklar', css: 'off', icon: 'help' },
};
