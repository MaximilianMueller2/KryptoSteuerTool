import { chartContext, forcesReading } from './force-readings';
import { influence } from './testing';

describe('Was bewegt diese Aktie?', () => {
  it('nennt den größten Anteil und erklärt den Rest', () => {
    const r = forcesReading(influence());
    expect(r.headline).toBe('Vor allem die Firma und ihre Branche');
    expect(r.shares.map((s) => s.text)).toEqual(['31\u00a0%', '8\u00a0%', '61\u00a0%']);
    expect(r.beta).toBe('Bewegte sich der S&P 500 um 1\u00a0%, ging die Aktie im Schnitt um 1,6\u00a0% mit.');
    expect(r.recent).toBe('Seit dem 27.11.2026: −8,3\u00a0%. Der Gesamtmarkt allein erklärt −5,1\u00a0%.');
    expect(r.days.map((d) => [d.text, d.reason])).toEqual([['−6,4\u00a0%', 'nach Quartalszahlen'], ['+9,1\u00a0%', 'Anlass hier nicht bekannt']]);
  });

  it('die Anteile ergeben auch gerundet hundert', () => {
    const r = forcesReading(influence({ market: 33.4, tech: 33.4, own: 33.2 }));
    expect(r.shares.reduce((n, s) => n + s.share, 0)).toBe(100);
  });

  it('sagt es, wenn der Markt oder die Technologie überwiegt oder die Aktie gegenläufig war', () => {
    expect(forcesReading(influence({ market: 55, tech: 5, own: 40 })).headline).toBe('Vor allem der Gesamtmarkt');
    expect(forcesReading(influence({ market: 20, tech: 50, own: 30 })).headline).toBe('Vor allem Technologie-Aktien');
    expect(forcesReading(influence({ beta: -0.4 })).beta).toContain('im Schnitt um 0,4\u00a0% in die Gegenrichtung');
    expect(forcesReading(influence({ beta: 0.02 })).beta).toBe('Vom S&P 500 hing die Aktie kaum ab.');
  });

  it('schreibt nie „−0,0“', () => {
    expect(forcesReading(influence({ recent: { from: '2026-11-27', percent: -0.02, market: 0.03 } })).recent).toContain(': 0,0\u00a0%. Der Gesamtmarkt allein erklärt 0,0\u00a0%.');
  });

  it('nennt neben dem Chart, was ein Muster überholen kann', () => {
    const dates = { last: '2026-10-29', next: '2027-01-28', from: null, to: null, offDays: 2, checked: 8, moves: [{ day: '2026-10-29', percent: -6 }, { day: '2026-07-30', percent: 4 }], usualMove: 1.4 } as unknown as Parameters<typeof chartContext>[1];
    expect(chartContext(influence(), dates)).toBe('31\u00a0% der Bewegung kamen zuletzt vom Gesamtmarkt, davon weiß ein Muster nichts. Um den 28.01.2027 kommen voraussichtlich Quartalszahlen. Danach bewegte sich der Kurs zuletzt im Schnitt um 5,0\u00a0%, sonst um 1,4\u00a0%.');
    expect(chartContext(null, null)).toBeNull();
  });
});
