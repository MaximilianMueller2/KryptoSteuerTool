import { sessionAxis } from './session-axis';

/** Sieben Stundenkerzen je Werktag, ab Montag, 14. Dezember 2026. */
const hours = (days: number) => Array.from({ length: days * 7 }, (_, i) => {
  const day = Math.floor(i / 7);
  return new Date(2026, 11, 14 + day + 2 * Math.floor(day / 5), 15 + (i % 7)).getTime();
});

describe('sessionAxis', () => {
  it('beschriftet nur Tage mit Handel und lässt das Wochenende aus', () => {
    const axis = sessionAxis(hours(10), (i) => i * 10, 700, true);
    expect(axis.labels.map((l) => l.text)).toEqual(['15.', '16.', '17.', '18.', '21.', '22.', '23.', '24.', '25.']);
    // Jeder Tag ist gleich breit, auch der nach dem Wochenende.
    expect(axis.labels[4].x - axis.labels[3].x).toBe(70);
    expect(axis.periods).toEqual([{ x: 345, text: 'Dez 2026' }]);
  });

  it('zeigt bei wenigen Tagen Stunden, ohne sich zu überdecken', () => {
    const axis = sessionAxis(hours(2), (i) => i * 20, 300, true);
    expect(axis.labels[0].text).toMatch(/Uhr$/);
    for (let i = 1; i < axis.labels.length; i++) expect(axis.labels[i].x - axis.labels[i - 1].x).toBeGreaterThanOrEqual(34);
    expect(axis.starts).toEqual([140]);
  });

  it('teilt lange Zeiträume in Monate und Jahre', () => {
    const days = Array.from({ length: 400 }, (_, i) => Date.UTC(2025, 9, 1) + i * 86_400_000).filter((d) => ![0, 6].includes(new Date(d).getUTCDay()));
    const axis = sessionAxis(days, (i) => i * 3, days.length * 3, false);
    expect(axis.labels.slice(0, 4).map((l) => l.text)).toEqual(['Nov', 'Dez', 'Jan', 'Feb']);
    expect(axis.periods.map((p) => p.text)).toEqual(['2025', '2026']);
  });

  it('bleibt ohne Kerzen leer', () => expect(sessionAxis([], () => 0, 100, true).labels).toEqual([]));
});
