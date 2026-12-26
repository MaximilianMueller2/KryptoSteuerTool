import { favourite, outcomeText, record } from './ai-readings';
import { analysisOf } from './testing';

describe('KI-Analyse in Worten', () => {
  it('vergleicht nach 90 Tagen mit beiden Angaben', () => {
    expect(outcomeText(analysisOf())).toBeNull();
    const text = outcomeText(analysisOf({ outcome: { direction: 'down', change: -14.25 } }))!.replace(/\s/g, ' ');
    expect(text).toContain('−14,3 %, also „Fallend“');
    expect(text).toContain('die KI 25 % angegeben, die Kursschwankung allein 24 %');
  });

  it('zählt nur abgelaufene Analysen und keinen Gleichstand als Treffer', () => {
    expect(record([analysisOf()])).toBeNull();
    const tie = analysisOf({ outcome: { direction: 'up', change: 20 } });
    tie.report.scenarios = tie.report.scenarios.map((s) => ({ ...s, probability: s.direction === 'down' ? 20 : 40 }));
    expect(favourite(tie)).toBeNull();
    const text = record([analysisOf(), tie, analysisOf({ outcome: { direction: 'up', change: 12 } })])!;
    expect(text).toContain('für 2 Analysen');
    expect(text).toContain('1-mal');
    expect(text).toContain('zu wenige');
  });
});
