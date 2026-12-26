import { AiAnalysis, AiDirection } from '../../core/api/ai-api';
import { formatPercent } from '../../core/charts/scales';

/** Texte der KI-Analyse. Reine Funktionen. */

export const DIRECTIONS: Record<AiDirection, { name: string; range: string; icon: string }> = {
  up: { name: 'Steigend', range: 'mehr als 10 % höher', icon: 'trending_up' },
  sideways: { name: 'Seitwärts', range: 'höchstens 10 % Unterschied', icon: 'trending_flat' },
  down: { name: 'Fallend', range: 'mehr als 10 % tiefer', icon: 'trending_down' },
};

/** Wahrscheinlichstes Szenario; `null` bei Gleichstand. */
export function favourite(analysis: AiAnalysis): AiDirection | null {
  const [first, second] = [...analysis.report.scenarios].sort((a, b) => b.probability - a.probability);
  return first.probability === second.probability ? null : first.direction;
}

/** Was aus einer Analyse wurde, in einem Satz; `null`, solange die 90 Tage laufen. */
export function outcomeText(analysis: AiAnalysis): string | null {
  const { outcome } = analysis;
  if (!outcome) return null;
  const given = analysis.report.scenarios.find((s) => s.direction === outcome.direction)!.probability;
  const change = `${outcome.change < 0 ? '−' : '+'}${formatPercent(Math.abs(outcome.change), 1)}`;
  return `Nach 90 Tagen: ${change}, also „${DIRECTIONS[outcome.direction].name}“. Dafür hatte die KI ${given} % angegeben, die Kursschwankung allein ${formatPercent(analysis.base[outcome.direction] * 100, 0)}.`;
}

/** Bisherige Trefferquote über alle abgelaufenen Analysen; `null`, solange es keine gibt. */
export function record(analyses: AiAnalysis[]): string | null {
  const done = analyses.filter((a) => a.outcome);
  if (done.length === 0) return null;
  const hits = done.filter((a) => favourite(a) === a.outcome!.direction).length;
  return `Bisher sind für ${done.length} ${done.length === 1 ? 'Analyse' : 'Analysen'} die 90 Tage vorbei. Das wahrscheinlichste Szenario der KI trat ${hits}-mal ein.${done.length < 20 ? ' Das sind zu wenige Fälle für ein Urteil.' : ''}`;
}
