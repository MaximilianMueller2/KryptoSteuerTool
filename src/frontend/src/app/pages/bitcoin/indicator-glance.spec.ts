import { cyclePhases, glances } from './indicator-glance';
import { bitcoinView } from './testing';

describe('Indikatoren auf einen Blick', () => {
  const rows = (view = bitcoinView()) => new Map(glances(view).flatMap((g) => g.rows).map((r) => [r.name, r]));

  it('kürzt jeden Indikator auf Wert, Richtung und Stelle zwischen kalt und überhitzt', () => {
    const r = rows();
    expect(glances(bitcoinView()).map((g) => g.id)).toEqual(['zyklus', 'bewertung', 'trend', 'stimmung']);
    expect(r.get('Abstand zum Höchststand')?.value).toBe('am Höchststand');
    expect(r.get('Balanced Price')).toMatchObject({ value: '1,25-fach' });
    expect(r.get('200-Day MA')).toMatchObject({ value: '+25,1 %', arrow: 'up', tone: 'good' });
    expect(r.get('Bull Market Support Band')).toMatchObject({ value: 'darüber', tone: 'good' });
    expect(r.get('Pi Cycle Top')).toMatchObject({ value: 'kein Signal', meter: 80 });
    expect(r.get('Fear & Greed (alternative.me)')).toMatchObject({ value: '22 · große Angst', meter: 22 });
  });

  it('wertet steigende Zinsen als Bremse', () => {
    expect(rows().get('Fed Funds Rate')).toMatchObject({ value: '3,75 %', arrow: 'down', tone: 'good', note: 'zuletzt gesenkt' });
    const raised = rows(bitcoinView({ fedRate: [{ day: '2026-01-10', value: 4 }, { day: '2026-12-10', value: 4.25 }] }));
    expect(raised.get('Fed Funds Rate')).toMatchObject({ arrow: 'up', tone: 'bad' });
  });

  it('lässt weg, wozu Daten fehlen', () => {
    const r = rows(bitcoinView({ rainbow: null, rainbowPosition: null, fearGreed: [], fedRate: [], fedBalance: [], gauge: null }));
    for (const name of ['Rainbow Chart', '2-Year MA Multiplier', 'Fear & Greed (alternative.me)', 'Fed Funds Rate', 'Fed Balance Sheet']) expect(r.has(name), name).toBe(false);
  });

  it('ordnet die Jahre des Zyklus ab dem Halving', () => {
    expect(cyclePhases(bitcoinView())).toEqual([{ name: 'Halving', current: false }, { name: 'Hoch', current: false }, { name: 'Abstieg', current: true }, { name: 'Erholung', current: false }]);
  });
});
