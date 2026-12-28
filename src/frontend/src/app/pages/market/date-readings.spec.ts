import { EventKind } from '../../core/api/market-api';
import { berlinDay, dateRows, untilText, whenText } from './date-readings';

const kind = (id: string, assets: string[], ...days: string[]): EventKind => ({ id, name: id, about: '', assets, source: 'x', url: 'https://example.org', next: days.map((day) => ({ day, atUtc: `${day}T13:30:00Z` })) });

describe('date-readings', () => {
  it('sagt, wie lange es noch dauert', () => {
    expect(['2026-12-28', '2026-12-29', '2027-01-08', '2027-06-06'].map((d) => untilText(d, '2026-12-28'))).toEqual(['heute', 'morgen', 'in 11 Tagen', 'in 5 Monaten']);
  });

  it('nennt die deutsche Uhrzeit, auch im Sommer, und lässt sie weg, wenn sie nicht feststeht', () => {
    expect(whenText({ day: '2027-01-08', atUtc: '2027-01-08T13:30:00Z' })).toBe('Freitag, 14:30 Uhr');
    expect(whenText({ day: '2027-07-14', atUtc: '2027-07-14T12:30:00Z' })).toBe('Mittwoch, 14:30 Uhr');
    expect(whenText({ day: '2027-06-06', atUtc: null })).toBe('Sonntag');
  });

  it('kennt den Tag in Deutschland kurz nach Mitternacht', () => {
    expect(berlinDay(new Date('2026-12-28T23:30:00Z'))).toBe('2026-12-29');
  });

  it('zeigt nur Termine, die einen der Werte betreffen', () => {
    const rows = dateRows([kind('gas', ['gas'], '2027-01-07', '2027-01-14'), kind('ernte', ['wheat', 'corn'], '2027-01-12')], ['gas'], '2027-01-02');
    expect(rows).toHaveLength(1);
    expect(rows[0]).toMatchObject({ id: 'gas', dayOfMonth: '7', month: 'Jan', until: 'in 5 Tagen', soon: true, later: '14.01.2027' });
  });
});
