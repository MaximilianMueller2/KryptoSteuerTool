import { TestBed } from '@angular/core/testing';
import { text } from '../../../testing';
import { FACTORS } from './factor-list';
import { ForecastFactors } from './forecast-factors';

describe('ForecastFactors', () => {
  it('zählt je Umgang und nennt jeden Einfluss', async () => {
    const f = TestBed.createComponent(ForecastFactors);
    await f.whenStable();
    const all = FACTORS.flatMap((g) => g.factors);
    expect(text(f, 'factors')).toContain(`${all.filter((x) => x.use === 'counts').length}Zählt mit`);
    for (const x of all) expect(text(f, 'factors')).toContain(x.name);
  });

  it('nennt nichts doppelt innerhalb eines Bereichs', () => {
    for (const g of FACTORS) expect(new Set(g.factors.map((x) => x.name)).size).toBe(g.factors.length);
  });
});
