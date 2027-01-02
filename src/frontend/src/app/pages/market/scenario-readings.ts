import { ScaleId, Scenario, ScenarioRecord, ScenarioStep, ScenarioView } from '../../core/api/forecast-api';
import { daySpan, monthSpan } from '../../core/charts/scales';
import { chance, priceSpan, roughUsd } from './forecast-readings';

/** Szenarien nach Elliott in Worten. Reine Funktionen. */

export const SCALES: Record<ScaleId, { name: string; until: string }> = {
  weeks: { name: 'Wochen', until: 'in 4 Monaten' },
  months: { name: 'Monate', until: 'in einem Jahr' },
  years: { name: 'Jahre', until: 'in 4 Jahren' },
};

const RANKS = ['Am wahrscheinlichsten', 'Auch möglich', 'Weniger wahrscheinlich'];
/** Unwahrscheinlichere Szenarien zählen zu „offen“. */
const SHOWN = 0.05;

const REASONS: Record<Scenario['kind'], string> = {
  Count: 'Die Zählung läuft weiter wie bisher.',
  Turn: 'Die vorige Bewegung ist vorbei, der Kurs dreht.',
  Straight: 'Die übliche Gegenbewegung bleibt aus.',
  Broken: 'Die Zählung stellt sich als falsch heraus.',
};

/** Mit diesem Schritt ist das Szenario eingetreten; davor liegt höchstens eine Gegenbewegung. */
export const decisive = (s: Scenario): number => Math.max(0, s.steps.findIndex((step) => step.chance === s.chance));

/** Kursbereich, der kleinere Kurs zuerst. */
export const stepRange = (s: ScenarioStep): string => priceSpan(Math.min(s.from, s.to), Math.max(s.from, s.to));

export const stepWhen = (s: ScenarioStep, scale: ScaleId): string => (scale === 'weeks' ? daySpan(s.early, s.late) : monthSpan(s.early, s.late));

/** „Aufwärts“ oder „Erst rauf, dann runter“. */
export function scenarioTitle(s: Scenario): string {
  const goal = s.steps[decisive(s)];
  if (s.steps[0].up !== goal.up) return goal.up ? 'Erst runter, dann rauf' : 'Erst rauf, dann runter';
  return goal.up ? 'Aufwärts' : 'Abwärts';
}

/** Der Unterschied zu den anderen Szenarien in einem Satz: welche Grenze zuerst fällt. */
function scenarioSays(s: Scenario): string {
  const [first, goal] = [s.steps[0], s.steps[decisive(s)]];
  const [from, limit] = [roughUsd(goal.from), roughUsd(s.limit)];
  if (first.up !== goal.up) return goal.up ? `Fällt erst unter ${roughUsd(first.from)} und steigt dann über ${from}.` : `Steigt erst über ${roughUsd(first.from)} und fällt dann unter ${from}.`;
  return goal.up ? `Steigt über ${from}, ohne vorher unter ${limit} zu fallen.` : `Fällt unter ${from}, ohne vorher über ${limit} zu steigen.`;
}

/** `detour`: erst eine Gegenbewegung; dann nennt `says` die Grenze nicht. Folgeschritte nennen den Anteil der Fälle dieses Szenarios. */
export interface ScenarioCard { rank: string; title: string; says: string; detour: boolean; reason: string; up: boolean; share: number; chance: string; limit: string; scenario: Scenario; steps: { up: boolean; wave: string; range: string; when: string; chance: string; later: boolean }[] }

export function scenarioCards(view: ScenarioView): ScenarioCard[] {
  return view.scenarios.filter((s) => s.chance >= SHOWN).slice(0, RANKS.length).map((s, i) => {
    const goal = decisive(s);
    return {
      rank: RANKS[i], title: scenarioTitle(s), says: scenarioSays(s), detour: s.steps[0].up !== s.steps[goal].up, reason: REASONS[s.kind], up: s.steps[goal].up, share: s.chance, chance: chance(s.chance), scenario: s,
      limit: `Hinfällig ${s.steps[goal].up ? 'unter' : 'über'} ${roughUsd(s.limit)}`,
      steps: s.steps.map((step, k) => ({ up: step.up, wave: step.label && `Welle ${step.label}`, range: stepRange(step), when: stepWhen(step, view.id), chance: chance(k > goal ? step.chance / s.chance : step.chance), later: k > goal })),
    };
  });
}

/** Anteil der Verläufe ohne eines der gezeigten Szenarien. */
export const openShare = (cards: ScenarioCard[]): number => Math.max(0, 1 - cards.reduce((sum, c) => sum + c.share, 0));

export function scenarioReading(view: ScenarioView): string {
  const [first] = scenarioCards(view);
  if (!first) return 'In diesem Zeitraum zeichnet sich kein klarer Weg ab.';
  const goal = first.steps[decisive(first.scenario)];
  return `Am ehesten (${first.chance}): ${first.title.toLowerCase()} auf ${goal.range}, ${view.id === 'weeks' ? 'etwa' : 'im Zeitraum'} ${goal.when}`.replace(/\.?$/, '.');
}

export const recordReading = (r: ScenarioRecord): string => `Rückblick: Der wahrscheinlichste Weg bekam in ${r.cases} früheren Fällen im Schnitt ${chance(r.named)} und trat in ${chance(r.happened)} ein.${r.inside ? ` Trat er ein, lag der Kurs an ${chance(r.inside)} der Tage im Korridor.` : ''}`;
