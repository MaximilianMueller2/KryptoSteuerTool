import { crashResult, riskReview, riskView } from './testing';
import { crashRow, dialPosition, headline, limits, percent, recordText, reviewText, weightOf } from './risk-readings';

describe('Worte des Black-Swan-Barometers', () => {
  it('teilt den Tacho nach Vielfachen des Üblichen und bleibt am Anschlag stehen', () => {
    expect(dialPosition(0, 0.07)).toBe(0);
    expect(dialPosition(0.035, 0.07)).toBeCloseTo(0.25);
    expect(dialPosition(0.07, 0.07)).toBeCloseTo(0.375);
    expect(dialPosition(0.105, 0.07)).toBeCloseTo(0.5);
    expect(dialPosition(0.21, 0.07)).toBeCloseTo(0.75);
    expect(dialPosition(0.99, 0.07)).toBe(1);
  });

  it('sagt die Chance im Vergleich zum Üblichen', () => {
    expect(headline(riskView())).toBe('Die Gefahr eines Absturzes ist etwas kleiner als sonst: 5 %, üblich sind 7 %.');
    expect(headline(riskView({ chance: 0.07 }))).toContain('etwa so groß wie sonst');
    expect(headline(riskView({ chance: 0.1 }))).toContain('etwas größer als sonst');
    expect(headline(riskView({ chance: 0.25 }))).toContain('viel größer als sonst');
    expect(percent(0.004)).toBe('unter 1 %');
    expect(percent(0)).toBe('0 %');
  });

  it('nennt bei jedem Anzeichen, ob es half', () => {
    const record = { since: 1961, months: 90, phases: 1, after: 0.2, else: 0.05, steady: true };
    expect(recordText(record)).toBe('Seit 1961 schlug es in einer Phase an. Danach folgte in 20 % der Monate ein Absturz, sonst in 5 %. Das galt in beiden Hälften der Zeit.');
    expect(recordText({ ...record, steady: false })).toContain('nicht in beiden Hälften');
    expect(recordText({ ...record, after: 0.03 })).toContain('Geholfen hat es nicht.');
  });

  it('verschweigt verpasste Abstürze und Fehlalarme nicht', () => {
    const app = crashResult();
    expect(limits(app)).toBe('Vor 2 von 3 Abstürzen standen in den Monaten davor weniger als zwei Zeichen auf Warnung. Von 13 Warnungen kam nach 4 wirklich ein Absturz. Insgesamt war die Rechnung nur um 5 % genauer als der bloße Durchschnitt.');
    expect(app.crashes.map((c) => crashRow(c, 4).warned)).toEqual(['schon vor dem Fall', 'März 2020, da fehlten schon 23 %', 'nie']);
    expect(crashRow(app.crashes[0], 4)).toEqual({ name: 'Okt. 2007 bis Feb. 2009', depth: '−53 %', before: '2 von 4', warned: 'schon vor dem Fall', late: false });
  });

  it('erklärt, ob die Prüfung der KI noch zählt', () => {
    expect(reviewText(null, 0, null)).toBeNull();
    expect(reviewText('Active', 1 / 3, '2027-01-24T10:00:00Z')).toBe('Zählt zu 33 % mit, spätestens bis 24.01.2027.');
    expect(reviewText('Old', 0, null)).toContain('älter als vier Wochen');
    expect(reviewText('Moved', 0, null)).toContain('10 %');
    expect(weightOf(riskReview().report.scenarios[0])).toBe(9);
  });
});
