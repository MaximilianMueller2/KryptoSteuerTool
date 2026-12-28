import { CheckQuestion } from '../../core/api/equities-api';
import { answerOf, impliedOf, money, readingOf, yearSeries } from './equity-readings';
import { equitySheet, missing, period } from './testing';

const plain = (s: string) => s.replace(/[\u00a0\u202f]/g, ' ');
const q = (id: CheckQuestion['id']) => equitySheet().check.questions.find((x) => x.id === id)!;

describe('Aktien-Check in Worten', () => {
  it('beantwortet jede Frage mit einem Wort und einem Satz', () => {
    const all = equitySheet().check.questions.map((x) => answerOf(x, 'Ready'));
    expect(all.map((a) => a.word)).toEqual(['wächst stark', 'verdient sehr gut', 'teuer', 'ordentlich', 'schwankt wenig']);
    expect(all.map((a) => plain(a.text))).toEqual([
      'Umsatz +14 % je Jahr, Gewinn -3 % je Jahr.', 'Von 100 Umsatz bleiben 25 im laufenden Geschäft.', 'Kostet 41 Jahresgewinne.',
      'Die Schulden wären in 2,6 Jahren bezahlt, wenn alles Geld dorthin ginge.', 'Übliche Schwankung 25 % im Jahr, größter Rückgang 12 %.',
    ]);
  });

  it('nennt den Grund, wenn eine Skala fehlt', () => {
    expect(answerOf(missing('Price', 'Loss'), 'Ready').text).toContain('Verlust');
    expect(answerOf(missing('Solid', 'Bank'), 'Ready').text).toContain('Schulden zum Geschäft');
    expect(answerOf(missing('Growth'), 'NoContact').text).toContain('E-Mail-Adresse');
    expect(answerOf(missing('Growth'), 'NotListed').text).toContain('US-Börsenaufsicht');
    expect(answerOf(missing('Growth'), 'Loading').text).toContain('geladen');
    expect(answerOf(missing('Calm', 'NoPrices'), 'Ready').word).toBeNull();
  });

  it('schreibt Schrumpfen und Schuldenfreiheit aus', () => {
    expect(answerOf({ ...q('Growth'), position: 10, readings: [{ id: 'revenueGrowth', value: -4, score: 10 }] }, 'Ready').word).toBe('schrumpft');
    expect(answerOf({ ...q('Solid'), position: 100, readings: [{ id: 'netCash', value: 5, score: 100 }] }, 'Ready').text).toBe('Mehr Geld als Schulden.');
    expect(answerOf({ ...q('Solid'), position: 0, readings: [{ id: 'debtYears', value: 99, score: 0 }] }, 'Ready').text).toContain('kommt kein Geld herein');
  });

  it('zeigt Werte mit englischem Begriff und deutscher Erklärung', () => {
    expect(readingOf({ id: 'pe', value: 41.26, score: 1 }, 'USD')).toMatchObject({ term: 'P/E Ratio', value: '41,3' });
    expect(readingOf({ id: 'debtYears', value: 99, score: 0 }, 'USD')!.value).toBe('nie');
    expect(readingOf({ id: 'days', value: 300, score: null }, 'USD')).toBeNull();
  });

  it('rechnet Beträge in Milliarden mit Währung', () => {
    expect(plain(money(3.94e11, 'USD'))).toBe('394 Mrd. $');
    expect(plain(money(-1.25e8, 'EUR'))).toBe('-125 Mio. €');
  });

  it('macht aus Jahren Balken mit gemeinsamer Nulllinie', () => {
    const series = yearSeries(equitySheet().numbers!);
    expect(series.map((s) => s.title)).toEqual(['Umsatz', 'Gewinn', 'Freier Geldzufluss']);
    const profit = series[1];
    expect(profit.bars.map((b) => b.label)).toEqual(['2023', '2024', '2025', 'zuletzt']);
    expect(profit.zero).toBeCloseTo(33.3, 1);
    expect(profit.bars[1]).toMatchObject({ bottom: 0, negative: true });
    expect(yearSeries({ ...equitySheet().numbers!, years: [period(2025, { capex: null })], latest: period(2025, { capex: null }) }).map((s) => s.title)).toEqual(['Umsatz', 'Gewinn']);
  });

  it('stellt verlangtes und bisheriges Wachstum gegenüber', () => {
    expect(impliedOf({ growthPercent: 18, pastPercent: 14.2 })).toMatchObject({ needs: '18\u00a0%', past: '14\u00a0%', verdict: 'Der Kurs setzt etwa das bisherige Tempo voraus.' });
    expect(impliedOf({ growthPercent: 30, pastPercent: 10 }).verdict).toContain('deutlich mehr');
    expect(impliedOf({ growthPercent: 2, pastPercent: 10 }).verdict).toContain('weniger');
    expect(impliedOf({ growthPercent: 60, pastPercent: null })).toMatchObject({ needs: 'über 60\u00a0%', past: null });
  });
});
