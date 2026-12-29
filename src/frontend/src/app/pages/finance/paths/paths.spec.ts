import { IdeasView, MixLevel, MixRecord, MixesView } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { Levers } from '../levers/levers';
import { Paths } from './paths';
import { costOver, lesson, nextLevel, pathsOf } from './paths-view';

const mix = (level: MixLevel, growth: number, swing: number): MixRecord => ({ level, weights: { stocks: 0, bonds: 0, cash: 1, gold: 0 }, growth, swing, fall: 0, losses: [0, 0, 0, 0], oneOff: { better: 0.7, worstNow: 0, worstSplit: 0 } });
const mixes: MixesView = { from: '2000-07-01', to: '2026-11-01', months: 316, mixes: [mix('Savings', 0, 0), mix('Cautious', 0.035, 0.031), mix('Balanced', 0.05, 0.058), mix('Growth', 0.058, 0.084), mix('Bold', 0.064, 0.115)] };
const input = { start: 0, monthly: 300, level: 'Savings' as MixLevel, save: 100, earn: 200, other: 'Balanced' as MixLevel, years: 10 };
const by = (id: string, x = input) => pathsOf(mixes, x).find((p) => p.id === id)!;

describe('Wege im Vergleich', () => {
  it('rechnet ohne Zinsen genau und lässt vom höheren Einkommen die Hälfte übrig', () => {
    expect(by('now').value).toBeCloseTo(36_000, 6);
    expect([by('save').gain, by('earn').gain].map(Math.round)).toEqual([12_000, 12_000]);
    expect(by('mix').gain).toBeGreaterThan(0);
    expect(by('all').gain).toBeGreaterThan(by('save').gain + by('earn').gain);
    expect(by('all').width).toBe(100);
    const balanced = by('now', { ...input, level: 'Balanced' });
    expect(balanced.low).toBeLessThan(balanced.value);
    expect(balanced.high).toBeGreaterThan(balanced.value);
  });

  it('sagt, was am meisten bringt, und warnt bei der mutigeren Anlage', () => {
    expect(lesson(pathsOf(mixes, { ...input, level: 'Balanced', other: 'Growth', save: 300, years: 5 }), 5)).toBe('Über 5 Jahre bringt „Weniger ausgeben“ am meisten, und das hängt nicht von Kursen ab.');
    expect(lesson(pathsOf(mixes, { ...input, start: 200_000, other: 'Bold', years: 20 }), 20)).toContain('„Anders anlegen“ am meisten, dafür schwankt');
    expect(lesson(pathsOf(mixes, { ...input, level: 'Balanced', other: 'Balanced', save: 100, earn: 200 }), 10)).toContain('etwa gleich viel');
    expect(lesson(pathsOf(mixes, { ...input, other: 'Savings', save: 0, earn: 0 }), 10)).toBeNull();
  });

  it('schlägt die nächste Stufe vor und rechnet Ausgaben auf lange Sicht', () => {
    expect([nextLevel('Balanced'), nextLevel('Bold')]).toEqual(['Growth', 'Growth']);
    expect(costOver(mixes, null, 50, 0, 10)).toEqual({ paid: 6000, grown: null });
    expect(costOver(mixes, 'Balanced', 0, 1000, 10).grown).toBeCloseTo(1000 * 1.05 ** 10, 6);
  });
});

describe('Was bringt dich am schnellsten weiter?', () => {
  it('belegt mit eigenen Zahlen vor und behält eigene Eingaben bei neuen Daten', async () => {
    const fixture = setup(Paths).create();
    for (const [k, v] of Object.entries({ mixes, level: null, start: 10_000, monthly: 400, possible: 137, inflation: 2 })) fixture.componentRef.setInput(k, v);
    await fixture.whenStable();
    const field = () => el(fixture, 'path-save-in') as HTMLInputElement;
    expect(field().value).toBe('140');
    expect(text(fixture, 'path-now')).toContain('400 € im Monat, Stufe „Vorsichtig“');
    expect(text(fixture, 'paths')).toContain('noch keine Stufe gewählt');
    field().value = '250';
    field().dispatchEvent(new Event('input'));
    (el(fixture, 'path-years-10') as HTMLElement).click();
    fixture.componentRef.setInput('possible', 80);
    fixture.componentRef.setInput('level', 'Growth');
    await fixture.whenStable();
    expect(field().value).toBe('250');
    expect(text(fixture, 'path-mix')).toContain('Stufe „Offensiv“ statt „Wachstum“');
    expect(text(fixture, 'paths-lesson')).toContain('Über 10 Jahre');
    field().value = 'viel';
    field().dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(el(fixture, 'path-now')).toBeNull();
  });
});

describe('Kosten auf lange Sicht', () => {
  it('zeigt die Summe und nur mit eigener Stufe, was daraus geworden wäre', async () => {
    const ideas = { open: [{ id: 'idea:own:a', kind: 'OwnHabit', name: 'Kaffee', amount: 1200, gain: 1200 }], accepted: [], hidden: [], refreshing: false } as unknown as IdeasView;
    const fixture = setup(Levers).create();
    fixture.componentRef.setInput('ideas', ideas);
    await fixture.whenStable();
    expect(text(fixture, 'levers-long')).toContain('Das sind etwa 6.000 €.');
    fixture.componentRef.setInput('mixes', mixes);
    fixture.componentRef.setInput('level', 'Balanced');
    (el(fixture, 'levers-20') as HTMLElement).click();
    await fixture.whenStable();
    expect(text(fixture, 'levers-long')).toContain('Das sind etwa 12.000 €, angelegt in deiner Stufe „Ausgewogen“ üblicherweise 20.000 €.');
  });
});
