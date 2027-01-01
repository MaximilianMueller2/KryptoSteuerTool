import { AiAnalysis, AiDirection, AiRange, AiRecord, AiTopic, AiVerdict } from '../../core/api/ai-api';
import { formatNumber, formatPercent } from '../../core/charts/scales';

/** Texte der KI in der Prognose. Reine Funktionen. */

/** Name je Thema, das die App nicht messen kann. */
export const TOPICS: Record<AiTopic, string> = {
  policy: 'Erwartete Zinsschritte', data: 'Konjunkturdaten gegen Erwartung', liquidity: 'Weltweite Liquidität', budget: 'US-Haushalt & Politik', etf: 'Zu- und Abflüsse der Bitcoin-Fonds',
  derivatives: 'Terminmarkt & Optionen', regulation: 'Regulierung', geopolitics: 'Geopolitik', companies: 'Unternehmen & Staaten', technology: 'Netzwerk & Miner', systemic: 'Systemische Risiken', sentiment: 'Anlegerstimmung',
  earnings: 'Gewinne & Ausblick', valuation: 'Bewertung', trade: 'Zölle & Handel', politics: 'Politik & Steuern', currency: 'Währung', flows: 'Zu- und Abflüsse der Fonds',
  supply: 'Förderung & Angebot', costs: 'Förderkosten', curve: 'Terminkurve', inventories: 'Lagerbestände', china: 'Nachfrage, vor allem aus China', weather: 'Wetter & Ernte', shipping: 'Sanktionen & Seewege', dollar: 'US-Dollar & Zinsen', centralbanks: 'Käufe der Notenbanken', speculators: 'Positionen der Spekulanten',
  results: 'Geschäftszahlen & Ausblick', estimates: 'Gewinnschätzungen', customers: 'Kunden, Lieferanten & Konkurrenz', industry: 'Branche', position: 'Marktstellung & Produkte', state: 'Zinsen, Steuern & Programme',
  capital: 'Rückkäufe, Übernahmen & Schulden', management: 'Führung & Bilanz',
};

export const DIRECTIONS: Record<AiDirection, { name: string; range: string; icon: string }> = {
  up: { name: 'Steigend', range: 'mehr als 10 % höher', icon: 'trending_up' },
  sideways: { name: 'Seitwärts', range: 'höchstens 10 % Unterschied', icon: 'trending_flat' },
  down: { name: 'Fallend', range: 'mehr als 10 % tiefer', icon: 'trending_down' },
};

export const VERDICTS: Record<AiVerdict, { name: string; icon: string }> = {
  supports: { name: 'Spricht dafür', icon: 'check_circle' },
  open: { name: 'Unklar', icon: 'help' },
  doubts: { name: 'Spricht dagegen', icon: 'cancel' },
};

/** Was die KI an einer Spanne verändert hat, in wenigen Worten. */
export function shift(app: AiRange, ai: AiRange): string {
  const change = (ai.middle / app.middle - 1) * 100;
  const width = Math.log(ai.high / ai.low) / Math.log(app.high / app.low);
  const middle = Math.abs(change) < 0.5 ? null : `Mitte ${formatPercent(Math.abs(change), 1)} ${change > 0 ? 'höher' : 'tiefer'}`;
  const spread = width > 1.05 ? 'breitere Spanne' : width < 0.95 ? 'engere Spanne' : null;
  const parts = [middle, spread].filter((p) => p !== null);
  if (parts.length === 0) return 'Unverändert übernommen.';
  const text = parts.join(', ');
  return `${text[0].toUpperCase()}${text.slice(1)}.`;
}

/** Was aus einer Analyse wurde, in einem Satz; `null`, solange die 90 Tage laufen. */
export function outcomeText(analysis: AiAnalysis): string | null {
  const { outcome, base } = analysis;
  if (!outcome || !base) return null;
  const given = analysis.report.scenarios.find((s) => s.direction === outcome.direction)!.probability;
  const change = `${outcome.change < 0 ? '−' : '+'}${formatPercent(Math.abs(outcome.change), 1)}`;
  return `Nach 90 Tagen: ${change}, also „${DIRECTIONS[outcome.direction].name}“. Dafür hatte die KI ${given} % angegeben, die App ${formatPercent(base[outcome.direction] * 100, 0)}.`;
}

/** Wer bisher näher lag, KI oder App, über alle abgelaufenen Spannen. */
export function recordText(name: string, r: AiRecord): string {
  const [ai, app] = [r.aiError, r.appError].map((e) => formatPercent(e * 100, 1));
  const winner = Math.abs(r.aiError - r.appError) < 0.002 ? 'Beide lagen gleich nah am späteren Kurs' : r.aiError < r.appError ? `${name} lag näher am späteren Kurs` : 'Die App allein lag näher am späteren Kurs';
  const few = r.checks < 20 ? ' Das sind zu wenige Fälle für ein Urteil.' : '';
  return `${winner}: ${name} im Schnitt ${ai} daneben, die App ${app}. In der Spanne lag er bei ${name} ${formatNumber(r.aiInside)}-mal, bei der App ${formatNumber(r.appInside)}-mal von ${formatNumber(r.checks)}.${few}`;
}
