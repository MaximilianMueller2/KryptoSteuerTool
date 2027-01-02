import { decisive, openShare, recordReading, scenarioCards, scenarioReading, scenarioTitle } from './scenario-readings';
import { scenarioOf } from './testing';

const plain = (text: string) => text.replaceAll('\u00a0', ' ');

describe('Deutung der Szenarien', () => {
  it('nennt Rang, Richtung, Bereich, Zeitraum und Grenze', () => {
    const [first, second] = scenarioCards(scenarioOf());
    expect([first.rank, first.title, first.chance, first.limit].map(plain)).toEqual(['Am wahrscheinlichsten', 'Aufwärts', '62 %', 'Hinfällig unter 140 $']);
    expect(first.steps.map((s) => [s.wave, s.range, s.later].join(' | ')).map(plain)).toEqual(['Welle 3 | 240 – 300 $ | false', 'Welle 4 | 200 – 220 $ | true']);
    expect([second.rank, second.title, second.limit, second.steps[0].wave].map(plain)).toEqual(['Auch möglich', 'Abwärts', 'Hinfällig über 240 $', '']);
  });

  it('sagt je Szenario, woran es sich vom anderen unterscheidet', () => {
    const [first, second] = scenarioCards(scenarioOf());
    expect(plain(first.says)).toBe('Steigt über 240 $, ohne vorher unter 140 $ zu fallen.');
    expect(plain(second.says)).toBe('Fällt unter 140 $, ohne vorher über 240 $ zu steigen.');
    const [count] = scenarioOf().scenarios;
    const up = { ...count.steps[0], from: 210, to: 230, chance: 0.7 };
    const [detour] = scenarioCards(scenarioOf({ scenarios: [{ ...count, chance: 0.4, limit: 300, steps: [up, { ...up, up: false, from: 140, to: 120, chance: 0.4 }] }] }));
    expect(plain(detour.says)).toBe('Steigt erst über 210 $ und fällt dann unter 140 $.');
    expect([first.detour, detour.detour]).toEqual([false, true]);
  });

  it('nennt für Folgeschritte den Anteil der Fälle dieses Szenarios', () => {
    expect(scenarioCards(scenarioOf())[0].steps.map((s) => plain(s.chance))).toEqual(['62 %', '65 %']);
  });

  it('erkennt den entscheidenden Schritt nach einer Gegenbewegung', () => {
    const [count] = scenarioOf().scenarios;
    const detour = { ...count, chance: 0.4, steps: [{ ...count.steps[0], up: false, chance: 0.7 }, { ...count.steps[0], up: true, chance: 0.4 }] };
    expect(decisive(detour)).toBe(1);
    expect(scenarioTitle(detour)).toBe('Erst runter, dann rauf');
  });

  it('rechnet seltene Szenarien zu „offen“', () => {
    const view = scenarioOf();
    const cards = scenarioCards({ ...view, scenarios: [...view.scenarios, { ...view.scenarios[1], chance: 0.02 }] });
    expect(cards).toHaveLength(2);
    expect(openShare(cards)).toBeCloseTo(0.1);
  });

  it('fasst das wahrscheinlichste in einem Satz mit genau einem Punkt zusammen', () => {
    expect(plain(scenarioReading(scenarioOf()))).toBe('Am ehesten (62 %): aufwärts auf 240 – 300 $, im Zeitraum März bis Juni 2024.');
    expect(scenarioReading(scenarioOf({ id: 'weeks' }))).toMatch(/[^.]\.$/);
    expect(scenarioReading(scenarioOf({ scenarios: [] }))).toContain('kein klarer Weg');
  });

  it('stellt der genannten Chance die Trefferquote gegenüber', () => {
    expect(plain(recordReading(scenarioOf().record!))).toBe('Rückblick: Der wahrscheinlichste Weg bekam in 70 früheren Fällen im Schnitt 66 % und trat in 63 % ein.');
  });
});
