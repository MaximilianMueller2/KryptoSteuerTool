import { partsOf } from '../../core/navigation/current-view';
import { recordOf, recordsOf, valueView } from './testing';
import { byVerdict, evidence, signalName } from './signal-texts';
import { crossSince, standing, valueGlances, valueText, viewsOf } from './value-readings';
import { chartsOf, spread } from './value-charts';

describe('Indikatoren eines Werts', () => {
  const rows = (id: string, view = valueView()) => Object.fromEntries((valueGlances(view, recordsOf()).find((g) => g.id === id)?.rows ?? []).map((r) => [r.name, r.value]));

  it('fasst jeden Indikator in einer Zeile zusammen', () => {
    expect(rows('trend')).toEqual({ '50-Day MA': '+5,3 %', '200-Day MA': '+25,0 %', 'Golden Cross': 'seit 10.08.2026', '12-Month Momentum': '+25,0 %', 'Relative Strength': '−3,4 %' });
    expect(rows('momentum')).toEqual({ RSI: '74 · überkauft', 'Weekly RSI': '28 · überverkauft', MACD: 'lässt nach', 'Bollinger Bands': 'Mitte' });
    expect(rows('bewertung')).toEqual({ 'Mayer Multiple': '1,25', 'Abstand zum Jahreshoch': '−12,0 %', 'Schwankung (Volatility)': '14 %' });
    expect(rows('monate')).toEqual({ 'Dezember bisher': '+2,0 %', 'Dezember im Schnitt': '+5,0 %' });
    expect(rows('bilanz')).toEqual({ 'Half in beiden Zeiträumen': '1 von 4', Uneinheitlich: '1 von 4', 'Half nicht': '1 von 4' });
  });

  it('lässt weg, wofür die Geschichte fehlt, und kennt Monatswerte', () => {
    const month = valueView({ monthly: true, lines: { month10: [null, 100], drawdown: [null, -5], momentum: [null, 3] }, days: [0, 31], closes: [100, 110], compared: null });
    expect(rows('trend', month)).toEqual({ '10-Month MA': '+10,0 %', '12-Month Momentum': '+3,0 %' });
    expect(rows('momentum', month)).toEqual({});
    // Ein Monatsmittel steht erst nach dem Monat fest, „bisher“ wäre falsch.
    expect(rows('monate', { ...month, months: [{ year: 2025, month: 11, change: 0.01, running: false }, { year: 2026, month: 11, change: -0.08, running: false }] })['November 2026']).toBe('−8,0 %');
    expect(partsOf(viewsOf(true)).map((v) => v.id)).toEqual(['ueberblick', 'bilanz', 'bewertung', 'trend', 'monate']);
    expect(chartsOf(month).map((c) => c.id)).toEqual(['ma', 'momentum', 'drawdown']);
    expect(spread(month, month.closes)).toHaveLength(59);
    expect(crossSince(valueView({ lines: {} }))).toBeNull();
    expect(standing([1, 2, 3])).toBeNull();
  });

  it('zeichnet über Wochenenden weiter und nennt den Kurs in seiner Einheit', () => {
    expect(spread(valueView(), valueView().closes).slice(3, 9)).toEqual([104, 105, 105, 105, 106, 107]);
    const text = Object.fromEntries(chartsOf(valueView()).map((c) => [c.id, c.reading]));
    expect(text['ma']).toBe('Der Kurs liegt 25,0 % über dem 200-Day MA. Golden Cross seit 10.08.2026.');
    expect(text['macd']).toContain('lässt nach');
    expect(text['relative']).toBe('In 90 Tagen 3,4 % schlechter als Aktien weltweit.');
    expect(valueText(valueView(), 87.26)).toBe('87,3');
    expect(valueText(valueView({ unit: 'Unze' }), 3711.2)).toBe('3.711 €');
    expect(valueText(valueView({ currency: 'USD', unit: '' }), 1691.4)).toBe('1.691\u00a0$');
  });

  it('belegt ein Signal in Worten und ordnet die verlässlichen nach vorn', () => {
    const [mayer, rsi, relative] = [recordOf(), recordsOf()[0], recordsOf()[3]];
    expect(signalName(mayer, 'stocks')).toBe('Mayer Multiple unter 0,8');
    expect(evidence(mayer, mayer.halves[0], 'stocks')).toBe('1999 bis 2010: In 21 von 22 Aktienmärkten lief das folgende Jahr besser als ein beliebiges. Im Mittel stand der Kurs danach 22 % höher als sonst. Das sind 6 getrennte Folgejahre.');
    expect(evidence(rsi, rsi.halves[1], 'crypto')).toBe('2011 bis 2025: In 24 von 24 Coins lief das folgende Jahr schlechter als ein beliebiges. Im Mittel stand der Kurs danach 2,3 % niedriger als sonst. Das sind 15 getrennte Folgejahre.');
    expect(evidence(relative, relative.halves[0], 'stocks')).toContain('kam nicht oft genug vor');
    expect(signalName(relative, 'crypto')).toBe('Stärker als Bitcoin');
    expect(byVerdict(recordsOf()).map((r) => r.verdict)).toEqual(['Helped', 'Mixed', 'Useless', 'Thin']);
  });
});
