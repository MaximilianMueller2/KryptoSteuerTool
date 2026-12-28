import { timeAxis } from './time-scale';

const day = (d: string) => Date.parse(`${d}T00:00:00Z`);
const axis = (from: string, to: string, width: number) => timeAxis(day(from), day(to), width);
const texts = (list: { text: string }[]) => list.map((l) => l.text);

describe('Zeitachse', () => {
  it('nennt oben die Monate und darunter mittig das Jahr', () => {
    const a = axis('2026-10-10', '2027-04-20', 700);
    expect(texts(a.labels)).toEqual(['Nov', 'Dez', 'Jan', 'Feb', 'Mär', 'Apr']);
    expect(texts(a.periods)).toEqual(['2026', '2027']);
    const january = a.labels[2].x;
    expect(a.starts).toEqual([january]);
    expect(a.periods[0].x).toBeCloseTo(january / 2);
    expect(a.periods[1].x).toBeCloseTo((january + 700) / 2);
    expect(a.ticks.filter((t) => t.big).map((t) => t.x)).toEqual([january]);
  });

  it('lässt auf dem Handy Monate aus, zeigt aber jeden als Strich', () => {
    const a = axis('2026-06-15', '2028-09-01', 280);
    expect(texts(a.labels)).toEqual(['Jul', 'Jan', 'Jul', 'Jan', 'Jul']);
    expect(a.ticks.length).toBe(27);
    expect(texts(a.periods)).toEqual(['2026', '2027', '2028']);
    expect(texts(axis('2026-06-15', '2027-12-31', 180).labels)).toEqual(['Jul', 'Jan', 'Jul']);
    expect(texts(axis('2026-06-15', '2027-12-31', 360).labels)).toEqual(['Jul', 'Okt', 'Jan', 'Apr', 'Jul', 'Okt']);
  });

  it('zeigt bei vielen Jahren nur Jahre, bei wenig Platz nur jedes zweite oder vierte', () => {
    expect(texts(axis('2015-01-01', '2026-12-31', 640).labels)).toEqual(['2015', '2016', '2017', '2018', '2019', '2020', '2021', '2022', '2023', '2024', '2025', '2026']);
    const phone = axis('2010-07-01', '2030-12-31', 300);
    expect(texts(phone.labels)).toEqual(['2012', '2016', '2020', '2024', '2028']);
    expect(phone.periods).toEqual([]);
  });

  it('nennt bei wenigen Wochen Tage und darunter den Monat', () => {
    const a = axis('2026-12-20', '2027-01-20', 640);
    expect(texts(a.labels)).toEqual(['21.', '23.', '25.', '27.', '29.', '1.', '3.', '5.', '7.', '9.', '11.', '13.', '15.', '17.', '19.']);
    expect(texts(a.periods)).toEqual(['Dez 2026', 'Jan 2027']);
    expect(texts(axis('2026-12-20', '2027-01-20', 200).labels)).toEqual(['20.', '25.', '1.', '5.', '10.', '15.', '20.']);
  });

  it('nennt bei Stundenkerzen Uhrzeiten in der Zeit des Geräts und darunter den Tag', () => {
    const [from, to] = [new Date(2026, 11, 27, 20).getTime(), new Date(2026, 11, 28, 20).getTime()];
    const a = timeAxis(from, to, 400, true);
    expect(texts(a.labels)).toEqual(['21 Uhr', '0 Uhr', '3 Uhr', '6 Uhr', '9 Uhr', '12 Uhr', '15 Uhr', '18 Uhr']);
    expect(texts(a.periods)).toEqual(['28. Dez 2026']);
  });

  it('überlappt nie, egal wie breit und wie lang', () => {
    for (const width of [180, 280, 420, 700, 1200]) {
      for (const days of [2, 9, 20, 45, 74, 76, 120, 200, 365, 550, 800, 1460, 2500, 4000, 6500]) {
        for (const offset of [0, 13, 170, 300]) {
          const from = day('2024-01-01') + offset * 86_400_000;
          const a = timeAxis(from, from + days * 86_400_000, width);
          const name = `${width} px, ${days} Tage ab ${offset}`;
          expect(a.labels.length + a.periods.length, name).toBeGreaterThan(0);
          for (const row of [a.labels, a.periods]) {
            for (let i = 1; i < row.length; i++) expect(row[i].x - row[i - 1].x, name).toBeGreaterThan(((row[i].text.length + row[i - 1].text.length) / 2) * 6.2);
          }
        }
      }
    }
  });
});
