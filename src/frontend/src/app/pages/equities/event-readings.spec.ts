import { describe, expect, it } from 'vitest';
import { insiderReading, recordRows, resultsAhead, resultsReading, stockRanges } from './event-readings';
import { equitySheet, insider, resultDates } from './testing';

const TODAY = '2026-12-28';
const forecast = equitySheet().forecast!;

describe('Ereignisse und Kursspanne einer Aktie', () => {
  it('rechnet die Spanne in den heutigen Kurs um und nennt keine Richtung', () => {
    const [week, month] = stockRanges(forecast, 200);
    expect(week.prices).toEqual([190, 194, 200, 206, 210]);
    expect(month.up).toBeNull();
    expect(recordRows(forecast)[1]).toEqual({ name: '1 Monat', outer: '80\u00a0%', inner: '53\u00a0%', periods: 8 });
  });

  it('warnt vor Quartalszahlen nur, wenn sie in die Spanne fallen', () => {
    expect(resultsAhead(forecast, resultDates({ next: '2027-01-27' }), TODAY)).toContain('27.');
    expect(resultsAhead(forecast, resultDates({ next: '2027-02-20' }), TODAY)).toBeNull();
    expect(resultsAhead(forecast, null, TODAY)).toBeNull();
  });

  it('nennt den geschätzten Termin samt früherem Fehler', () => {
    const r = resultsReading(resultDates(), TODAY);
    expect(r.text).toMatch(/in 30 Tagen, geschätzt.*höchstens 2 Tage daneben \(4 Termine/);
    expect(r.moves.map((m) => [m.text, m.width === 100, m.up])).toEqual([['−6,4\u00a0%', true, false], ['+3,1\u00a0%', false, true]]);
    expect(resultsReading(resultDates({ next: '2026-12-25', offDays: 0 }), TODAY).text).toMatch(/jeden Tag möglich.*traf diese Schätzung genau/);
    expect(resultsReading(resultDates({ next: null }), TODAY).headline).toBe('Termin nicht schätzbar');
    expect(resultsReading(null, TODAY).headline).toBe('Kein Termin ablesbar');
  });

  it('hebt Käufe hervor, ordnet Verkäufe ein und nennt Lücken', () => {
    const none = insiderReading(insider());
    expect(none).toMatchObject({ headline: 'Keine Käufe', good: false, gaps: null });
    expect(none.text).toContain('Normalfall');
    expect(none.text).toMatch(/3 Personen für 12.Mio\..\$, davon 9.Mio\..\$ lange vorher geplant/);
    const some = insiderReading(insider({ buyers: 1, boughtUsd: 2e6, sellers: 0, soldUsd: 0, plannedSoldUsd: 0, skipped: 4, unpriced: 1, buys: [{ day: '2026-12-01', role: '', usd: null }] }));
    expect(some.headline).toMatch(/^1 Person kaufte für 2.Mio/);
    expect(some.text).toBe('Verkauft hat niemand.');
    expect(some.gaps).toMatch(/4 Meldungen.*1 Geschäften/);
    expect(some.buys[0]).toMatchObject({ role: 'Führung', amount: 'Preis fehlt' });
  });
});
