import { ClearSignal, SignalEra, SignalId } from '../../core/api/forecast-api';
import { formatNumber } from '../../core/charts/scales';
import { move, phases } from './forecast-readings';

/** Name als Fachbegriff, Bedeutung in einem Satz. */
export const SIGNALS: Record<SignalId, { name: string; about: string }> = {
  '200-week': { name: 'Unter dem 200-Week MA', about: 'Der Kurs liegt unter dem Durchschnitt der letzten 200 Wochen.' },
  'realized-price': { name: 'Unter dem Realized Price', about: 'Der Kurs liegt unter dem durchschnittlichen Einstand aller Besitzer.' },
  'puell-low': { name: 'Puell Multiple unter 0,5', about: 'Die Miner nehmen nur halb so viel ein wie im Jahresschnitt.' },
  'lth-sopr': { name: 'LTH-SOPR unter 1', about: 'Selbst langjährige Halter verkaufen mit Verlust.' },
  'seller-exhaustion': { name: 'Seller Exhaustion', about: 'Viele Coins sind im Minus, trotzdem schwankt der Kurs kaum: Wer verkaufen wollte, hat verkauft.' },
  'trend-break': { name: 'Unter dem 20-Week MA nach Überhitzung', about: 'Der MVRV stand kürzlich sehr hoch, jetzt fällt der Kurs unter seinen 20-Wochen-Schnitt.' },
  'puell-high': { name: 'Puell Multiple sehr hoch', about: 'Die Miner nehmen so viel ein wie selten in den letzten vier Jahren.' },
  rhodl: { name: 'RHODL Ratio sehr hoch', about: 'Ungewöhnlich viel Vermögen steckt in frisch gekauften Coins.' },
  rotation: { name: 'Altcoin Rotation', about: 'Große andere Coins liefen in 90 Tagen viel besser als Bitcoin.' },
};

const percent = (share: number): string => formatNumber(share * 100);
const span = (shares: number[]): string => {
  const [low, high] = [percent(Math.min(...shares)), percent(Math.max(...shares))];
  return low === high ? `${low}\u00a0%` : `${low} bis ${high}\u00a0%`;
};

/** Wie oft der Kurs ein Jahr nach dem Signal höher stand, über alle Zeitabschnitte mit einem Fall. */
export function signalRecord(s: ClearSignal): string {
  const known = s.eras.filter((e) => e.phases > 0);
  if (!known.length) return 'Noch kein Fall, nach dem ein Jahr vergangen ist.';
  return `1 Jahr danach höher: ${span(known.map((e) => e.upShare))} der Fälle (${phases(known.reduce((sum, e) => sum + e.phases, 0))})`;
}

export const usualRecord = (eras: SignalEra[]): string => span(eras.map((e) => e.usualUp));

/** @param next Erstes Jahr des folgenden Abschnitts; fehlt beim letzten. */
export function eraReading(e: SignalEra, next?: number): string {
  const when = next ? `Bis ${next - 1}` : `Seit ${e.from}`;
  if (e.phases === 0) return `${when}: noch kein Fall.`;
  return `${when}: in ${percent(e.upShare)}\u00a0% der Fälle höher, im Mittel ${move(1 + e.change, 1)} (${phases(e.phases)}).`;
}

/** Stand auf einen Blick. Erst mehrere Signale einer Seite ohne Gegenstimme ergeben eine Richtung. */
export function signalSummary(signals: ClearSignal[]): { title: string; text: string; icon: string } {
  const count = (kind: ClearSignal['kind']) => { const all = signals.filter((s) => s.kind === kind); return { on: all.filter((s) => s.active).length, all: all.length, unknown: all.some((s) => s.active === null) }; };
  const [bottom, top] = [count('Bottom'), count('Top')];
  const title = `${bottom.on} von ${bottom.all} Boden-Signalen, ${top.on} von ${top.all} Top-Signalen aktiv.`;
  if (bottom.unknown || top.unknown) return { title, text: 'Für einige fehlen gerade Daten.', icon: 'help' };
  if (bottom.on >= 2 && top.on === 0) return { title, text: 'Das spricht auf Sicht von einem Jahr eher für einen Boden.', icon: 'trending_up' };
  if (top.on > 0 && bottom.on === 0) return { title, text: 'Das spricht auf Sicht von einem Jahr eher für ein Top.', icon: 'trending_down' };
  return { title, text: 'Daraus ergibt sich gerade keine klare Richtung.', icon: 'trending_flat' };
}
