import { addDays } from '../../core/charts/scales';
import { averageRoi, balancePhases, rateEvents, roiAfter } from './fed-readings';
import { bitcoinView } from './testing';

describe('Notenbank und Bitcoin', () => {
  const rates = [['2008-12-16', 0.25], ['2015-12-17', 0.5], ['2018-09-27', 2.25], ['2019-08-01', 2], ['2020-03-16', 0.25], ['2022-03-17', 0.5], ['2022-09-22', 3.25], ['2024-09-19', 5], ['2026-09-17', 4], ['2026-12-26', 4]]
    .map(([day, value]) => ({ day: day as string, value: value as number }));

  it('findet Zinsschritte je Art', () => {
    expect(rateEvents(rates, 'midterm')).toEqual(['2018-09-27', '2022-09-22']);
    expect(rateEvents(rates, 'firstHike')).toEqual(['2015-12-17', '2022-03-17']);
    expect(rateEvents(rates, 'firstCut')).toEqual(['2019-08-01', '2026-09-17']);
  });

  it('legt die Verläufe übereinander und mittelt nur abgeschlossene', () => {
    const view = bitcoinView({ start: '2026-01-01', closes: [10, 20, 40, 20, 40, 60, 90] });
    const lines = roiAfter(view, ['2025-12-01', '2026-01-01', '2026-01-04', '2026-01-06'], 2);
    expect(lines.map((l) => [l.running, l.values])).toEqual([[false, [1, 2, 4]], [false, [1, 2, 3]], [true, [1, 1.5]]]);
    expect(averageRoi(lines)).toEqual([1, 2, 3.5]);
    expect(averageRoi(lines.slice(1))).toEqual([]);
    expect(roiAfter(view, ['2026-01-02'], 2, 2)[0].values).toEqual([1, 2, 2]);
  });

  it('teilt die Bilanz in Phasen und schluckt kurze Ausschläge', () => {
    const start = '2024-01-01';
    // Ein Jahr Wachstum, danach gleich groß, mittendrin eine Woche Ausreißer.
    const fedBalance = Array.from({ length: 120 }, (_, i) => ({ day: addDays(start, i * 7), value: i < 52 ? 1000 + i * 10 : i === 90 ? 1530 : 1510 }));
    const phases = balancePhases(bitcoinView({ start, closes: Array.from({ length: 840 }, (_, i) => 100 + i), fedBalance }));
    expect(phases.map((p) => [p.move, p.running])).toEqual([['grow', false], ['hold', true]]);
    expect(phases[0].from).toBe('2024-04-01');
    expect(phases[1].change).toBeGreaterThan(0);
    expect(balancePhases(bitcoinView({ fedBalance: [] }))).toEqual([]);
  });
});
