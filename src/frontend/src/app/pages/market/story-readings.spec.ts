import { currencyText, dividendText, dividendWord, driverWord, figureTile, rateText, splitBars, stockText, tieWord } from './story-readings';
import { driverOf, storyOf } from './testing';

describe('Lesarten zum Hintergrund', () => {
  it('sagt in einem Wort, ob ein Bereich stützt oder bremst', () => {
    expect(driverWord(driverOf({ position: 0.5 }))?.text).toBe('stützt');
    expect(driverWord(driverOf({ position: -0.8 }))?.text).toBe('bremst');
    expect(driverWord(driverOf({ position: 0.1 }))?.text).toBe('gemischt');
    expect(driverWord(driverOf())).toBeNull();
  });

  it('erklärt die Währung aus Sicht von Anlegern in Euro', () => {
    const [month, year] = storyOf().splits;
    expect(currencyText(year, 'JPY')).toBe('Der Yen ist gegenüber dem Euro 20,0 % gefallen. Das hat dir 22,3 Punkte gekostet.');
    expect(currencyText(month, 'USD')).toBe('Der US-Dollar ist gegenüber dem Euro 0,7 % gestiegen. Das hat dir 0,7 Punkte gebracht.');
    expect(currencyText({ ...year, rate: 0 }, 'EUR')).toContain('handelt in Euro');
    expect(currencyText({ ...year, rate: null }, null)).toContain('viele Währungen');
    expect(currencyText({ ...year, rate: 0.01 }, 'USD')).toBe('Der US-Dollar steht gegenüber dem Euro wie zu Beginn.');
  });

  it('benennt die Teile passend und lässt den Euro als Währung weg', () => {
    const year = storyOf().splits[1];
    expect(splitBars(year, false).map((b) => [b.name, b.text])).toEqual([['Kurs', '+30,3'], ['Ausschüttungen', '+2,0'], ['Währung', '−22,3']]);
    expect(splitBars({ ...year, rate: 0 }, false).map((b) => b.id)).toEqual(['price', 'payout']);
    expect(splitBars(year, true)[0].name).toBe('Preis in US-Dollar');
    expect(splitBars({ ...year, parts: [{ id: 'valuation', points: -15 }] }, false)[0].name).toBe('Niedrigere Bewertung');
  });

  it('macht aus Zahlen der OECD eine Aussage', () => {
    const li = (value: number, change: number) => figureTile({ id: 'li', month: '2026-11-01', value, change, months: [] }).value;
    expect([li(101, 1), li(101, -1), li(99, -1), li(99, 1)]).toEqual(['Aufschwung', 'Abkühlung', 'Abschwung', 'Erholung']);
    const rate = figureTile({ id: 'irstci', month: '2026-11-01', value: -0.24, change: 0.05, months: [] });
    expect([rate.value, rate.word]).toEqual(['−0,2 %', 'kaum verändert']);
    expect(figureTile({ id: 'cp', month: '2026-11-01', value: 2.5, change: null, months: [] }).word).toBeNull();
  });

  it('rechnet Lager in übliche Einheiten um', () => {
    const level = { day: '2026-12-18', value: 423_309, average: 425_417, percent: -0.5, years: 5 };
    expect(stockText('oil', level)).toMatchObject({ now: '423 Mio. Fass', word: { text: 'etwa so viel wie üblich' } });
    expect(stockText('gas', { ...level, value: 3834, percent: 6.3 })).toMatchObject({ now: '109 Mrd. m³', word: { tone: 'bad' } });
    expect(stockText('wheat', { ...level, day: '2026-01-01', value: 34.304, percent: -5.3, years: 10 })).toMatchObject({ now: '125 Tage', word: { tone: 'good' } });
  });

  it('ordnet Ausschüttung und Gleichlauf ein', () => {
    expect([97, 50, 10].map((rank) => dividendWord({ yield: 3, rank }))).toEqual(['eher günstig', 'üblich', 'eher teuer']);
    expect(dividendWord({ yield: 0, rank: 0 })).toBeNull();
    expect(dividendWord(null)).toBeNull();
    expect([dividendText({ yield: -0.01, rank: 5 }), dividendText({ yield: 1.18, rank: 3 })]).toEqual(['keine', '1,2 %']);
    expect([-0.01, 0.49, -0.2].map(rateText)).toEqual(['unverändert', '+0,5 in 6 Mon.', '−0,2 in 6 Mon.']);
    expect([0.98, 0.7, 0.4].map(tieWord)).toEqual(['fast wie die Welt', 'ähnlich wie die Welt', 'eher eigener Weg']);
  });
});
