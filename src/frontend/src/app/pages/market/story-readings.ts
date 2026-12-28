import { AssetStory, CountryFigure, DividendLevel, FigureId, MarketDriver, ReturnSplit, SplitPart, SplitPeriod, StockLevel } from '../../core/api/market-api';
import { formatMonth, formatNumber } from '../../core/charts/scales';
import { signedPercent } from './worlds';

export interface Word { text: string; tone: 'good' | 'neutral' | 'bad' }

/** Wirkung eines Bereichs in einem Wort. */
export function driverWord(d: MarketDriver): Word | null {
  if (d.position === null) return null;
  return d.position > 1 / 3 ? { text: 'stützt', tone: 'good' } : d.position < -1 / 3 ? { text: 'bremst', tone: 'bad' } : { text: 'gemischt', tone: 'neutral' };
}

export const SPLIT_PERIODS: Record<SplitPeriod, string> = { month: '30 Tage', quarter: '90 Tage', year: '1 Jahr', five: '5 Jahre' };

const PARTS: Record<SplitPart, string> = { price: 'Kurs', mixed: 'Kurse und Währungen', payout: 'Ausschüttungen', currency: 'Währung', earnings: 'Gewinne der Firmen', valuation: 'Höhere oder niedrigere Bewertung' };

/** Name mit Artikel, wie er am Satzanfang steht. */
const CURRENCIES: Record<string, string> = {
  USD: 'Der US-Dollar', CAD: 'Der kanadische Dollar', GBP: 'Das britische Pfund', CHF: 'Der Schweizer Franken', SEK: 'Die schwedische Krone', JPY: 'Der Yen', CNY: 'Der chinesische Yuan', INR: 'Die indische Rupie', TWD: 'Der Taiwan-Dollar',
  KRW: 'Der koreanische Won', HKD: 'Der Hongkong-Dollar', AUD: 'Der australische Dollar', BRL: 'Der brasilianische Real', MXN: 'Der mexikanische Peso', ZAR: 'Der südafrikanische Rand',
};

export interface SplitBar { id: SplitPart; name: string; points: number; text: string }

/** Punkte mit Vorzeichen; ohne „%“, weil sich Teile zu Prozentpunkten addieren. */
export const signedPoints = (v: number): string => signedPercent(v)!.replace(/\s%$/, '');

export function splitBars(split: ReturnSplit, commodity: boolean): SplitBar[] {
  // Beim Euro als Währung gibt es nichts zu zeigen.
  return split.parts.filter((p) => p.id !== 'currency' || split.rate !== 0)
    .map((p) => ({ id: p.id, name: p.id === 'price' && commodity ? 'Preis in US-Dollar' : p.id === 'valuation' ? (p.points < 0 ? 'Niedrigere Bewertung' : 'Höhere Bewertung') : PARTS[p.id], points: p.points, text: signedPoints(p.points) }));
}

/** Was die Währung ausgemacht hat, in einem Satz. */
export function currencyText(split: ReturnSplit, currency: string | null): string {
  if (currency === 'EUR') return 'Dieser Markt handelt in Euro. Eine Währung spielt für dich keine Rolle.';
  if (currency === null || split.rate === null) return 'Hier stecken viele Währungen drin. Ihr Anteil lässt sich nicht getrennt zeigen.';
  const [name, points] = [CURRENCIES[currency] ?? currency, split.parts.find((p) => p.id === 'currency')?.points ?? 0];
  if (Math.abs(split.rate) < 0.05) return `${name} steht gegenüber dem Euro wie zu Beginn.`;
  return `${name} ist gegenüber dem Euro ${formatNumber(Math.abs(split.rate), 1)} % ${split.rate > 0 ? 'gestiegen' : 'gefallen'}. Das hat dir ${formatNumber(Math.abs(points), 1)} Punkte ${points > 0 ? 'gebracht' : 'gekostet'}.`;
}

export interface FigureTile { id: FigureId; name: string; value: string; word: string | null; note: string; months: number[] }

const FIGURES: Record<FigureId, { name: string; digits: 0 | 1 | 2; up: string; down: string }> = {
  li: { name: 'Konjunktur', digits: 1, up: '', down: '' },
  cp: { name: 'Inflation', digits: 1, up: 'steigt', down: 'sinkt' },
  irlt: { name: 'Zins für 10 Jahre', digits: 1, up: 'steigt', down: 'sinkt' },
  irstci: { name: 'Zins für einen Tag', digits: 1, up: 'steigt', down: 'sinkt' },
  unemp: { name: 'Arbeitslosenquote', digits: 1, up: 'steigt', down: 'sinkt' },
};

/** Weniger ist bei der Rundung der Quellen keine Bewegung. */
const STILL = 0.15;

/** Frühindikator der OECD: 100 ist das langjährige Mittel. */
function phase(f: CountryFigure): string {
  const rising = (f.change ?? 0) > 0;
  return f.value >= 100 ? (rising ? 'Aufschwung' : 'Abkühlung') : rising ? 'Erholung' : 'Abschwung';
}

export function figureTile(f: CountryFigure): FigureTile {
  const def = FIGURES[f.id];
  const month = formatMonth(f.month);
  if (f.id === 'li') return { id: f.id, name: def.name, value: phase(f), word: null, note: `Frühindikator ${formatNumber(f.value, 1)}, normal ist 100 (${month})`, months: f.months };
  const word = f.change === null ? null : Math.abs(f.change) < STILL ? 'kaum verändert' : f.change > 0 ? def.up : def.down;
  return { id: f.id, name: def.name, value: `${formatNumber(f.value, def.digits).replace('-', '−')} %`, word, note: f.change === null ? month : `vor 6 Monaten ${formatNumber(f.value - f.change, def.digits).replace('-', '−')} % (Stand ${month})`, months: f.months };
}

/** Kubikfuß in Kubikmeter. */
const CUBIC_FEET = 0.0283168;

export interface StockText { title: string; now: string; usual: string; word: Word; about: string }

export function stockText(id: string, s: StockLevel): StockText {
  const crop = id !== 'oil' && id !== 'gas';
  const amount = (v: number) => (id === 'oil' ? `${formatNumber(v / 1000)} Mio. Fass` : id === 'gas' ? `${formatNumber(v * CUBIC_FEET)} Mrd. m³` : `${formatNumber((v / 100) * 365)} Tage`);
  const limit = id === 'oil' ? 3 : 5;
  return {
    title: crop ? 'Wie lange reicht der Vorrat der Welt?' : 'Wie voll sind die Lager in den USA?', now: amount(s.value), usual: amount(s.average),
    word: s.percent >= limit ? { text: 'mehr als üblich, das drückt eher den Preis', tone: 'bad' } : s.percent <= -limit ? { text: 'weniger als üblich, das stützt eher den Preis', tone: 'good' } : { text: 'etwa so viel wie üblich', tone: 'neutral' },
    about: crop
      ? `Vorrat am Ende des Erntejahrs ${s.day.slice(0, 4)}, geteilt durch den Verbrauch. Üblich ist der Schnitt der ${s.years} Ernten davor. Schätzung des US-Landwirtschaftsministeriums, die sich jeden Monat ändern kann.`
      : `Stand ${s.day.split('-').reverse().join('.')}. Üblich ist der Schnitt derselben Woche in den letzten ${s.years} Jahren, weil sich Lager mit der Jahreszeit füllen und leeren. Quelle: US-Energiebehörde.`,
  };
}

/** Rendite aus Ausschüttungen; ein Fonds, der praktisch nichts ausschüttet, sagt das. */
export const dividendText = (d: DividendLevel): string => (d.yield < 0.05 ? 'keine' : `${formatNumber(d.yield, 1)} %`);

/** Bewegung eines Zinses in sechs Monaten, in Prozentpunkten. */
export const rateText = (change: number): string => (Math.abs(change) < 0.05 ? 'unverändert' : `${signedPoints(change)} in 6 Mon.`);

/** Rang der Dividendenrendite: Viel Ausschüttung für den Preis spricht für einen eher günstigen Markt. */
export function dividendWord(d: AssetStory['dividend']): string | null {
  if (!d || d.rank === null || d.yield < 0.2) return null;
  return d.rank >= 67 ? 'eher günstig' : d.rank <= 33 ? 'eher teuer' : 'üblich';
}

export const tieWord = (tie: number): string => (tie >= 0.8 ? 'fast wie die Welt' : tie >= 0.6 ? 'ähnlich wie die Welt' : 'eher eigener Weg');
