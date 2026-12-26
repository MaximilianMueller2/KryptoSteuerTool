import { PATTERNS, hitRate, patternReading, studyRow, trendReading, turnSummary, zoneReading, zoneRecord } from './chart-readings';
import { patternOf, studyOf, studyRowOf, summaryOf, zoneOf } from './testing';

const plain = (text: string) => text.replaceAll('\u00a0', ' ');

describe('Deutungen der Chartanalyse', () => {
  it('nennt den Kurs, an dem ein Trend endet', () => {
    expect(plain(trendReading({ state: 'Up', since: 3, breakAt: 48688, broken: false }))).toContain('bis der Kurs unter 48.688 $ schließt');
    expect(plain(trendReading({ state: 'Down', since: 3, breakAt: 0.00000385, broken: true }))).toContain('schon über 0,00000385 $');
    expect(plain(trendReading({ state: 'Mixed', since: 3, breakAt: null, broken: false }))).toContain('keiner klaren Richtung');
  });

  it('sagt bei jedem Muster, was als Nächstes zählt', () => {
    expect(plain(patternReading(patternOf()))).toBe('Ausbruch nach oben bei 110 $. Ziel 120 $, hinfällig unter 105 $.');
    expect(plain(patternReading(patternOf({ id: 'BearishAbcd', up: false, stop: 112, target: 90 })))).toBe('Wende nach unten ab 110 $. Ziel 90,00 $, hinfällig über 112 $.');
    expect(plain(patternReading(patternOf({ state: 'Forming', entry: null })))).toContain('erst mit einem Schlusskurs über 110 $');
    expect(plain(patternReading(patternOf({ state: 'Forming', up: null, stop: null, target: null })))).toContain('außerhalb der Linien');
    expect(plain(patternReading(patternOf({ state: 'Stopped' })))).toContain('gescheitert');
  });

  it('stellt die Trefferquote immer dem Zufall gegenüber', () => {
    const study = studyOf();
    expect(plain(hitRate(studyRow(study, '4h', 'DoubleBottom', true)))).toBe('40 % (sonst 35 %)');
    expect(studyRow(study, '4h', 'DoubleBottom', false)).toBeNull();
    expect(studyRow(study, '4h', 'Rectangle', null)).toBeNull();
    expect(hitRate(null)).toBe('–');
    expect(hitRate(studyRowOf({ cases: 0, right: 0 }))).toBe('–');
  });

  it('fasst Zonen über alle Zeitebenen zusammen', () => {
    expect(turnSummary([summaryOf()])).toContain('Auf keiner Zeitebene');
    const text = turnSummary([summaryOf({ timeframe: '1h', topZone: zoneOf({ isTop: true }) }), summaryOf({ timeframe: '1d', bottomZone: zoneOf() }), summaryOf({ timeframe: '1w', bottomZone: zoneOf() })]);
    expect(text).toContain('eine mögliche Bodenzone auf 1 Tag und 1 Woche, eine mögliche Top-Zone auf 1 Stunde');
    expect(text).toContain('sicher ist es nicht');
  });

  it('unterscheidet offene, bestätigte und gebrochene Zonen', () => {
    expect(plain(zoneReading(zoneOf()))).toContain('noch nicht bestätigt');
    expect(plain(zoneReading(zoneOf({ confirmed: 26 })))).toBe('99,00 $ bis 104 $: bestätigt');
    expect(plain(zoneReading(zoneOf({ confirmed: 26, broken: 28 })))).toContain('gebrochen');
    expect(plain(zoneRecord(studyOf(), '4h', false))).toContain('hielten 32 % mindestens 60 Kerzen, an beliebigen Stellen waren es 30 %');
    expect(zoneRecord(studyOf(), '1w', true)).toContain('Zu wenige');
  });

  it('erklärt jedes Muster', () => {
    expect(Object.values(PATTERNS).every((p) => p.name && p.about.endsWith('.'))).toBe(true);
  });
});
