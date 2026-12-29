import { GrowthView, LongRun } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { Growth } from './growth';
import { about, chanceText, lossChance, valueAfter } from './growth-view';

const RUN: LongRun = { from: '2000-07-01', to: '2026-11-01', months: 316, growth: 0.0615, swing: 0.1412, worst: { peak: '2000-08-01', low: '2009-02-01', fall: 0.5598, back: null }, inflation: 1.9457 };

describe('Lange Sicht', () => {
  it('trifft die Werte einer Simulation mit unsicherem Durchschnitt', () => {
    // 20.000 Verläufe: 0 € und 300 € im Monat über 20 Jahre ergaben 73.801, 141.179 und 290.629 €.
    const of = (luck: -1 | 0 | 1) => valueAfter(RUN, 0, 300, 240, luck);
    expect(Math.abs(of(-1) / 73_801 - 1)).toBeLessThan(0.06);
    expect(Math.abs(of(0) / 141_179 - 1)).toBeLessThan(0.03);
    expect(Math.abs(of(1) / 290_629 - 1)).toBeLessThan(0.06);
    expect(valueAfter(RUN, 10_000, 0, 12, 0)).toBeCloseTo(10_615, 0);
    expect(valueAfter({ ...RUN, growth: 0 }, 100, 10, 12, 0)).toBeCloseTo(220, 6);
    expect(valueAfter(RUN, 500, 10, 0, 1)).toBe(500);
  });

  it('nennt die Gefahr eines Verlusts, die mit der Zeit sinkt', () => {
    expect(lossChance(RUN, 60)).toBeCloseTo(0.2, 1);
    expect(lossChance(RUN, 360)).toBeLessThan(lossChance(RUN, 60));
    expect(lossChance({ ...RUN, growth: 0 }, 60)).toBeCloseTo(0.5, 5);
    expect([0.02, 0.12, 0.2].map(chanceText)).toEqual(['in weniger als einem von zehn Fällen', 'in etwa einem von zehn Fällen', 'in etwa 2 von zehn Fällen']);
    expect([138_981, 94_400, 87, 4].map(about)).toEqual([140_000, 94_000, 87, 4]);
  });

  it('ist vorbelegt, rechnet beim Tippen und behält Eingaben bei neuen Daten', async () => {
    const { create } = setup(Growth);
    const fixture = create();
    const view: GrowthView = { run: RUN, securities: 10_000, invested: 300, refreshing: false };
    fixture.componentRef.setInput('view', view);
    await fixture.whenStable();
    const field = (id: string) => el(fixture, id) as HTMLInputElement;
    expect([field('growth-start').value, field('growth-monthly').value]).toEqual(['10.000', '300']);
    expect(text(fixture, 'growth-text')).toContain('Ohne jeden Gewinn wären es 82.000 €');
    expect(text(fixture, 'growth-fall')).toContain('bis heute nicht wieder erreicht');
    const before = text(fixture, 'growth-result');
    const type = async (id: string, value: string) => {
      field(id).value = value;
      field(id).dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    await type('growth-monthly', '100');
    (el(fixture, 'years-10') as HTMLButtonElement).click();
    fixture.componentRef.setInput('view', { ...view, invested: 500 });
    await fixture.whenStable();
    expect(field('growth-monthly').value).toBe('100');
    expect(text(fixture, 'growth-text')).toContain('22.000 €');
    expect(text(fixture, 'growth-result')).not.toBe(before);
    expect(el(fixture, 'growth-example')).toBeNull();
    await type('growth-start', 'viel');
    expect(el(fixture, 'growth-result')).toBeNull();
    await type('growth-start', '');
    await type('growth-monthly', '0');
    expect(el(fixture, 'growth-result')).toBeNull();
  });

  it('kennzeichnet einen Betrag, den niemand gemessen hat, als Beispiel', async () => {
    const { create } = setup(Growth);
    const fixture = create();
    fixture.componentRef.setInput('view', { run: RUN, securities: null, invested: null, refreshing: false } satisfies GrowthView);
    await fixture.whenStable();
    expect((el(fixture, 'growth-monthly') as HTMLInputElement).value).toBe('100');
    expect(text(fixture, 'growth-example')).toContain('Beispiel');
    fixture.componentRef.setInput('saving', 250);
    await fixture.whenStable();
    expect((el(fixture, 'growth-monthly') as HTMLInputElement).value).toBe('250');
    expect(el(fixture, 'growth-example')).toBeNull();
  });
});
