import { clampSpan, moveSpan, presetSpan, zoomSpan } from './span';

describe('Zeitspanne eines Schaubilds', () => {
  const bounds = { from: 0, to: 1000 };

  it('hält den Ausschnitt in den Grenzen und mindestens eine Woche breit', () => {
    expect(clampSpan({ from: -50, to: 200 }, bounds)).toEqual({ from: 0, to: 200 });
    expect(clampSpan({ from: 900, to: 1200 }, bounds)).toEqual({ from: 900, to: 1000 });
    expect(clampSpan({ from: 500, to: 501 }, bounds)).toEqual({ from: 497, to: 504 });
    expect(clampSpan({ from: 999, to: 1000 }, bounds)).toEqual({ from: 993, to: 1000 });
    expect(clampSpan({ from: 300, to: 200 }, bounds)).toEqual({ from: 200, to: 300 });
    expect(clampSpan({ from: 0, to: 5 }, { from: 0, to: 3 })).toEqual({ from: 0, to: 3 });
  });

  it('zoomt um den Punkt unter dem Zeiger', () => {
    expect(zoomSpan({ from: 0, to: 1000 }, bounds, 0.5, 250)).toEqual({ from: 125, to: 625 });
    expect(zoomSpan({ from: 125, to: 625 }, bounds, 4, 250)).toEqual({ from: 0, to: 1000 });
  });

  it('verschiebt, ohne die Breite zu ändern', () => {
    expect(moveSpan({ from: 100, to: 200 }, bounds, 50)).toEqual({ from: 150, to: 250 });
    expect(moveSpan({ from: 100, to: 200 }, bounds, -500)).toEqual({ from: 0, to: 100 });
    expect(moveSpan({ from: 100, to: 200 }, bounds, 5000)).toEqual({ from: 900, to: 1000 });
  });

  it('zählt vom letzten echten Tag zurück und zeigt etwas von der Fortschreibung', () => {
    expect(presetSpan(365, { from: 0, to: 1000 }, 1000)).toEqual({ from: 635, to: 1000 });
    expect(presetSpan(400, { from: 0, to: 1000 }, 700)).toEqual({ from: 300, to: 800 });
    expect(presetSpan(null, { from: 40, to: 1000 }, 700)).toEqual({ from: 40, to: 1000 });
  });
});
