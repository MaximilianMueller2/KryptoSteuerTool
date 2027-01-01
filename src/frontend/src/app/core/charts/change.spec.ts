import { changeTone, signedEur, signedPercent } from './change';

describe('Veränderung', () => {
  it('nennt Gewinn und Verlust mit Vorzeichen', () => {
    expect([signedEur(12.5), signedEur(-12.5), signedPercent(-3)].map((t) => t[0])).toEqual(['+', '−', '−']);
    expect([changeTone(12.5), changeTone(-12.5)]).toEqual(['up', 'down']);
  });

  it('stellt Unverändertes neutral dar, auch wenn nur die Rundung null ergibt', () => {
    expect([signedEur(0), signedEur(0.001), signedEur(-0.001)]).toEqual([signedEur(0), signedEur(0), signedEur(0)]);
    expect(signedEur(0)[0]).toBe('0');
    expect([changeTone(0), changeTone(-0.001)]).toEqual(['', '']);
  });
});
