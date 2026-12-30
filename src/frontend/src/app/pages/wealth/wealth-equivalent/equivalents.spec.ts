import { EQUIVALENTS } from './equivalents';
import { HIGHEST_EUR, LOWEST_EUR, around, barsOf, equivalentOf, replay } from './pick-equivalent';

const id = (v: number, past: (number | null)[] = []) => equivalentOf(v, replay(past))?.id ?? null;

describe('Größenordnung: Preise', () => {
  it('stehen der Größe nach, ohne große Sprünge und jeder mit Quelle und Stand', () => {
    const prices = EQUIVALENTS.map((e) => e.eur);
    expect(prices).toEqual([...prices].sort((a, b) => a - b));
    expect(new Set(EQUIVALENTS.map((e) => e.id)).size).toBe(EQUIVALENTS.length);
    prices.slice(1).forEach((p, i) => expect(p / prices[i]).toBeLessThan(6));
    for (const e of EQUIVALENTS) {
      expect(e.basis.length, e.id).toBeGreaterThan(5);
      expect(e.source.url, e.id).toMatch(/^https:\/\//);
      expect(e.asOf, e.id).toMatch(/^20\d\d(-\d\d)?$/);
    }
  });
});

describe('Größenordnung: Auswahl', () => {
  it('nimmt den nächsten Preis und seine Nachbarn, am Rand rückt sie nach innen', () => {
    for (const e of EQUIVALENTS) expect(id(e.eur)).toBe(e.id);
    expect(around(EQUIVALENTS[4])).toEqual(EQUIVALENTS.slice(3, 6));
    expect(around(EQUIVALENTS[0])).toEqual(EQUIVALENTS.slice(0, 3));
    expect(around(EQUIVALENTS.at(-1)!)).toEqual(EQUIVALENTS.slice(-3));
  });

  it('zeigt bei sehr kleinen und sehr großen Beträgen, bei null und bei Schulden nichts', () => {
    expect([0, -5_000, LOWEST_EUR - 1, HIGHEST_EUR + 1].map((v) => id(v))).toEqual([null, null, null, null]);
    expect(id(LOWEST_EUR)).toBe(EQUIVALENTS[0].id);
    expect(id(HIGHEST_EUR)).toBe(EQUIVALENTS.at(-1)!.id);
  });

  it('bleibt bei kleinen Schwankungen um eine Grenze stehen und wechselt erst bei einem deutlichen Unterschied', () => {
    const [a, b] = [EQUIVALENTS[3], EQUIVALENTS[4]];
    const border = Math.sqrt(a.eur * b.eur);
    expect(id(border * 1.05, [a.eur])).toBe(a.id);
    expect(id(border * 0.95, [b.eur])).toBe(b.id);
    expect(id(border * 0.95, [a.eur, border * 1.05, border * 0.96, border * 1.06])).toBe(a.id);
    expect(id(border * 1.2, [a.eur])).toBe(b.id);
  });

  it('überspringt unbekannte Tage und Tage ohne Vermögen', () => {
    const a = EQUIVALENTS[3];
    expect(replay([a.eur, null])?.id).toBe(a.id);
    expect(replay([a.eur, 0])).toBeNull();
    expect(replay([null, null])).toBeNull();
  });
});

describe('Größenordnung: Balken', () => {
  it('ordnet das Vermögen der Größe nach ein, alle auf derselben Skala ab null', () => {
    const [a, b, c] = EQUIVALENTS.slice(3, 6);
    const own = (b.eur + c.eur) / 2;
    const bars = barsOf(own, [a, b, c]);
    expect(bars.map((x) => x.id)).toEqual([a.id, b.id, 'eigenes', c.id]);
    expect(bars.at(-1)!.width).toBe(100);
    expect(bars[2].width).toBeCloseTo((own / c.eur) * 100, 9);
    expect(bars.filter((x) => x.own)).toHaveLength(1);
  });
});
