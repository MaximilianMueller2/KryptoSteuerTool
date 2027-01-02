import { partsOf } from '../../core/navigation/current-view';
import { factorOf, valueView } from './testing';
import { factorCharts } from './factor-charts';
import { factorGlances, factorRecords, missingNames, rankText } from './factor-readings';
import { against, evidence, ownEvidence, signalName } from './signal-texts';
import { valueGlances, viewsOf } from './value-readings';

describe('Fach-Indikatoren', () => {
  const rows = (id: string, view = factorOf()) => Object.fromEntries((factorGlances(view).find((g) => g.id === id)?.rows ?? []).map((r) => [r.name, r.value]));

  it('fasst Bewertung, Stimmung und Umfeld in je einer Zeile zusammen', () => {
    expect(rows('bewertung')).toEqual({ 'Buffett Indicator': '247 %' });
    expect(rows('stimmung')).toEqual({ Stimmung: '18 · Angst', VIX: '31,5 · Panik' });
    expect(rows('makro')).toEqual({ 'Yield Curve': '−0,4 % · umgekehrt', '10-Year Yield': '4,1 %', '3-Month Bill': '4,5 %' });
    // Ein hoher VIX heißt Angst und steht deshalb links wie eine niedrige Stimmung.
    expect(factorGlances(factorOf())[1].rows.map((r) => r.meter)).toEqual([18, 3]);
    expect(factorGlances(null).every((g) => g.rows.length === 0)).toBe(true);
    expect(missingNames(factorOf({ missing: ['cape', 'sahm'] }))).toBe('CAPE, Sahm Rule');
  });

  it('stellt sie neben die Kennzahlen aus dem Kurs', () => {
    const groups = valueGlances(valueView(), [], factorOf());
    expect(groups.map((g) => g.id)).toEqual(['trend', 'momentum', 'bewertung', 'stimmung', 'makro', 'monate', 'bilanz']);
    expect(groups[2].rows.map((r) => r.name)).toEqual(['Buffett Indicator', 'Mayer Multiple', 'Abstand zum Jahreshoch', 'Schwankung (Volatility)']);
    expect(viewsOf(false, 'stocks').map((v) => v.label)).toEqual(['Überblick', 'Bewertung', 'Trend', 'Stimmung & Umfeld']);
    expect(partsOf(viewsOf(false, 'stocks')).map((v) => v.id)).toEqual(['ueberblick', 'bilanz', 'bewertung', 'trend', 'momentum', 'muster', 'monate', 'stimmung', 'makro']);
    expect(partsOf(viewsOf(false, 'crypto')).map((v) => v.id)).not.toContain('makro');
  });

  it('nennt den Rang und übertreibt ihn nicht', () => {
    const line = factorOf().lines[0];
    expect(rankText(line)).toBe('höher als an 99 % der Zeit seit 1957');
    expect(rankText({ ...line, rank: 0 })).toBe('niedriger als an 99 % der Zeit seit 1957');
    expect(rankText({ ...line, rank: null })).toBe('');
  });

  it('zeichnet jede Reihe ab ihrem eigenen Beginn und zwei Zinsen gemeinsam', () => {
    const charts = Object.fromEntries(factorCharts(factorOf()).map((c) => [c.id, c]));
    expect(Object.keys(charts)).toEqual(['buffett', 'mood', 'vix', 'curve', 'yield10']);
    expect(charts['buffett'].start).toBe('1957-06-30');
    expect(charts['buffett'].lines[0].values).toEqual([50, ...new Array(30).fill(50), 246.7]);
    expect(charts['buffett'].later?.years).toBe(10);
    expect(charts['buffett'].note).toContain('Gemessen an den USA');
    expect(factorCharts(factorOf({ id: 'us' }))[0].note).toBeUndefined();
    // Der kurze Zins beginnt einen Tag später.
    expect(charts['yield10'].lines.map((l) => l.values)).toEqual([[4, 4, 4.1], [null, 4.4, 4.5]]);
    expect(charts['yield10'].reading).toBe('10-Year Yield 4,1 %, 3-Month Bill 4,5 %.');
    expect(charts['curve'].reading).toBe('Kurzfristige Zinsen liegen 0,4 Punkte über den langfristigen: Die Kurve ist umgekehrt.');
    expect(charts['vix'].reading).toBe('Heute 31,5: Panik, höher als an 97 % der Zeit seit 1999.');
    expect(factorCharts(null)).toEqual([]);
  });

  it('sagt, wenn ein Signal beim gezeigten Wert selbst nie galt', () => {
    const [high, fear] = factorRecords(factorOf());
    expect(signalName(high, 'stocks')).toBe('Buffett Indicator höher als an 80 % der Zeit davor');
    expect(against(high)).toBe(true);
    expect(ownEvidence(high)).toBe('Nur Deutschland: im ersten Zeitraum danach 4,7 % höher, im zweiten 1,5 % höher als sonst.');
    expect(against(fear)).toBe(false);
    expect(ownEvidence(fear)).toContain('im ersten Zeitraum danach zu selten, im zweiten 16,2 % höher');
    expect(evidence(fear, { ...fear.halves[1], cases: 1 }, 'stocks')).toContain('Das sind nur ein getrenntes Folgejahr');
  });
});
