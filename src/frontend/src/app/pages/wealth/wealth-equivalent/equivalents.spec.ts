import { EQUIVALENTS, KINDS } from './equivalents';
import { LOWEST_EUR, choicesFor, equivalentOf, next, ratioText, replay } from './pick-equivalent';

const id = (v: number, past: (number | null)[] = []) => equivalentOf(v, replay(past))?.id ?? null;

describe('Gegenwert: Liste', () => {
  it('steht nach Preis geordnet, ohne große Sprünge, von wenigen hundert Euro bis Milliarden', () => {
    const prices = EQUIVALENTS.map((e) => e.eur);
    expect(prices).toEqual([...prices].sort((a, b) => a - b));
    expect(new Set(EQUIVALENTS.map((e) => e.id)).size).toBe(EQUIVALENTS.length);
    prices.slice(1).forEach((p, i) => expect(p / prices[i]).toBeLessThan(5.5));
    expect(prices[0]).toBeLessThan(1000);
    expect(prices.at(-1)).toBeGreaterThan(1e9);
  });

  it('wechselt ab: höchstens drei Nachbarn derselben Art, und jede Art kommt vor', () => {
    EQUIVALENTS.slice(3).forEach((_, i) => expect(new Set(EQUIVALENTS.slice(i, i + 4).map((e) => e.kind)).size).toBeGreaterThan(1));
    expect(new Set(EQUIVALENTS.map((e) => e.kind))).toEqual(new Set(Object.keys(KINDS)));
  });

  it('nennt zu jedem Preis Quelle und Stand und zu jedem Bild Urheber, Lizenz und Fundstelle', () => {
    for (const e of EQUIVALENTS) {
      expect(e.basis.length, e.id).toBeGreaterThan(5);
      expect(e.source.url, e.id).toMatch(/^https:\/\//);
      expect(e.asOf, e.id).toMatch(/^20\d\d(-\d\d)?$/);
      expect(e.photo.alt.length, e.id).toBeGreaterThan(5);
      expect(e.photo.by.length, e.id).toBeGreaterThan(1);
      expect(e.photo.license, e.id).toMatch(/^(CC BY|CC0|Gemeinfrei)/);
      expect(e.photo.url, e.id).toMatch(/^https:\/\/commons\.wikimedia\.org\/wiki\/File:/);
    }
  });
});

describe('Gegenwert: Auswahl', () => {
  it('nimmt den Gegenstand, dessen Preis am nächsten liegt', () => {
    for (const e of EQUIVALENTS) expect(id(e.eur)).toBe(e.id);
    expect(id(9_000)).toBe('uhr');
  });

  it('zeigt unter dem kleinsten Preis, bei null und bei Schulden nichts', () => {
    expect([0, -5_000, LOWEST_EUR - 1].map((v) => id(v))).toEqual([null, null, null]);
    expect(id(LOWEST_EUR)).toBe(EQUIVALENTS[0].id);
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

  it('bietet weitere Gegenstände in ähnlicher Größe an und führt im Kreis zurück', () => {
    const start = equivalentOf(30_000, null)!;
    const choices = choicesFor(30_000, start);
    expect(choices.length).toBeGreaterThan(2);
    for (const c of choices) expect(30_000 / c.eur).toBeGreaterThan(0.35);
    let at = start;
    const seen = choices.map(() => (at = next(choices, at)).id);
    expect(new Set(seen).size).toBe(choices.length);
    expect(at.id).toBe(start.id);
  });

  it('hat auch weit über dem größten Preis noch einen Vergleich', () => {
    const last = EQUIVALENTS.at(-1)!;
    expect(id(last.eur * 20)).toBe(last.id);
    expect(ratioText(last.eur * 20, last)).toBe('Dein Vermögen entspricht etwa dem 20-Fachen von');
  });
});

describe('Gegenwert: Verhältnis in Worten', () => {
  const e = EQUIVALENTS[0];
  it.each([
    [1, 'Dein Vermögen entspricht ungefähr'],
    [0.92, 'Dein Vermögen entspricht ungefähr'],
    [1.09, 'Dein Vermögen entspricht ungefähr'],
    [0.8, 'Dein Vermögen entspricht etwa 80 % von'],
    [0.523, 'Dein Vermögen entspricht etwa 50 % von'],
    [1.42, 'Dein Vermögen entspricht etwa dem 1,4-Fachen von'],
    [2.04, 'Dein Vermögen entspricht etwa dem 2-Fachen von'],
  ])('%s-mal der Preis', (times, expected) => expect(ratioText(e.eur * times, e)).toBe(expected));
});
