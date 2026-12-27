import { TestBed } from '@angular/core/testing';
import { DEFAULT_AVERAGES, maName, maValid, movingAverage } from './averages';
import { MaSettings } from './ma-settings';

describe('Moving Averages', () => {
  it('rechnet einfach und exponentiell, erst mit vollem Fenster', () => {
    expect(movingAverage([1, 2, 3, 7], { length: 3, unit: 'D', kind: 'SMA' })).toEqual([null, null, 2, 4]);
    expect(movingAverage([1, 2, 3, 7], { length: 3, unit: 'D', kind: 'EMA' })).toEqual([null, null, 2, 4.5]);
    expect(movingAverage(Array(14).fill(5), { length: 2, unit: 'W', kind: 'SMA' }).filter((v) => v !== null)).toEqual([5]);
  });

  it('benennt und prüft Einstellungen', () => {
    expect(maName({ length: 21, unit: 'W', kind: 'EMA' })).toBe('21-Week EMA');
    expect(maName({ length: 50, unit: 'D', kind: 'SMA' })).toBe('50-Day MA');
    expect([1, 2, 210, 211, 2.5].map((length) => maValid({ length, unit: 'W', kind: 'SMA' }))).toEqual([false, true, true, false, false]);
  });

  it('merkt sich die Auswahl im Browser und verwirft Unlesbares', () => {
    localStorage.clear();
    const store = TestBed.inject(MaSettings);
    expect(store.list()).toEqual(DEFAULT_AVERAGES);
    store.add({ length: 20, unit: 'W', kind: 'SMA' });
    store.add({ length: 20, unit: 'W', kind: 'SMA' });
    store.remove(store.list()[0]);
    expect(store.list().map(maName)).toEqual(['200-Day MA', '200-Week MA', '20-Week MA']);

    TestBed.resetTestingModule();
    expect(TestBed.inject(MaSettings).list().map(maName)).toEqual(['200-Day MA', '200-Week MA', '20-Week MA']);
    localStorage.setItem('ks-moving-averages', '[{"length":-3}]');
    TestBed.resetTestingModule();
    expect(TestBed.inject(MaSettings).list()).toEqual(DEFAULT_AVERAGES);
    localStorage.clear();
  });
});
