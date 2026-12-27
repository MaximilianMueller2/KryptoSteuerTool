import { clearSignalOf } from './testing';
import { eraReading, signalRecord, signalSummary, usualRecord } from './signal-readings';

const plain = (text: string) => text.replaceAll('\u00a0', ' ');
const top = (active: boolean | null) => clearSignalOf({ id: 'rhodl', kind: 'Top', active });
const bottom = (active: boolean | null) => clearSignalOf({ active });

describe('Deutungen der Signale', () => {
  it('nennt eine Richtung nur, wenn die andere Seite schweigt', () => {
    expect(signalSummary([bottom(true), bottom(true), top(false)])).toMatchObject({ title: '2 von 2 Boden-Signalen, 0 von 1 Top-Signalen aktiv.', icon: 'trending_up' });
    expect(signalSummary([bottom(false), top(true)]).text).toContain('eher für ein Top');
    for (const mixed of [[bottom(true), bottom(true), top(true)], [bottom(true), top(false)], [bottom(false), top(false)]]) expect(signalSummary(mixed).text).toContain('keine klare Richtung');
    expect(signalSummary([bottom(true), bottom(true), top(null)]).text).toContain('fehlen gerade Daten');
  });

  it('fasst die Bilanz zusammen, ohne Fälle zu erfinden', () => {
    const [first, last] = clearSignalOf().eras;
    expect(plain(signalRecord(clearSignalOf()))).toBe('1 Jahr danach höher: 94 bis 100 % der Fälle (6 Phasen)');
    expect(plain(signalRecord(clearSignalOf({ eras: [first, { ...last, phases: 0, upShare: 0 }] })))).toBe('1 Jahr danach höher: 94 % der Fälle (3 Phasen)');
    expect(signalRecord(clearSignalOf({ eras: [{ ...first, phases: 0 }] }))).toContain('Noch kein Fall');
    expect(plain(usualRecord([first, last]))).toBe('63 bis 77 %');
  });

  it('beschreibt jeden Zeitabschnitt für sich', () => {
    const [first, last] = clearSignalOf().eras;
    expect(plain(eraReading(first, 2019))).toBe('Bis 2018: in 94 % der Fälle höher, im Mittel +100 % (3 Phasen).');
    expect(plain(eraReading({ ...last, phases: 1 }))).toBe('Seit 2019: in 100 % der Fälle höher, im Mittel +93 % (1 Phase).');
    expect(eraReading({ ...last, phases: 0 })).toBe('Seit 2019: noch kein Fall.');
  });
});
