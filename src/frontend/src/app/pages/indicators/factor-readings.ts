import { FactorId, FactorLine, FactorView, SignalRecord } from '../../core/api/indicator-api';
import { formatNumber } from '../../core/charts/scales';
import { signedPercent } from '../market/worlds';
import { Glance, GlanceGroup } from '../bitcoin/indicator-glance';

export type FactorArea = 'bewertung' | 'stimmung' | 'makro';
export interface FactorInfo { name: string; area: FactorArea; text: (v: number) => string; word?: (v: number) => string; /** Farbskala nach dem Rang: links günstig oder ängstlich, rechts teuer oder gierig. Bei `falling` heißen niedrige Werte teuer. */ meter?: 'rising' | 'falling' }

const percent = (digits: number) => (v: number) => `${formatNumber(v, digits).replace('-', '−')} %`;
const plain = (digits: number) => (v: number) => formatNumber(v, digits).replace('-', '−');

/** Name, Einheit und Ansicht jedes Fach-Indikators, in der Reihenfolge der Seite. */
export const FACTORS: Record<FactorId, FactorInfo> = {
  buffett: { name: 'Buffett Indicator', area: 'bewertung', text: percent(0), meter: 'rising' },
  cape: { name: 'CAPE', area: 'bewertung', text: plain(1), meter: 'rising' },
  premium: { name: 'Equity Risk Premium', area: 'bewertung', text: percent(1), meter: 'falling' },
  dividend: { name: 'Dividend Yield', area: 'bewertung', text: percent(1), meter: 'falling' },
  realPrice: { name: 'Real Price', area: 'bewertung', text: (v) => signedPercent(v)!, meter: 'rising' },
  goldSilver: { name: 'Gold/Silver Ratio', area: 'bewertung', text: plain(0) },
  mood: { name: 'Sentiment', area: 'stimmung', text: plain(0), word: (v) => (v < 20 ? 'Angst' : v > 80 ? 'Gier' : v < 40 ? 'eher ängstlich' : v > 60 ? 'eher gierig' : 'ausgeglichen') },
  vix: { name: 'VIX', area: 'stimmung', text: plain(1), word: (v) => (v > 30 ? 'Panik' : v > 20 ? 'unruhig' : v < 13 ? 'sehr ruhig' : 'ruhig'), meter: 'falling' },
  spread: { name: 'Credit Spread', area: 'stimmung', text: percent(1), meter: 'falling' },
  cot: { name: 'COT', area: 'stimmung', text: (v) => signedPercent(v)!, meter: 'rising' },
  optionVolatility: { name: 'Implied Volatility', area: 'stimmung', text: percent(0) },
  curve: { name: 'Yield Curve', area: 'makro', text: percent(1), word: (v) => (v < 0 ? 'umgekehrt' : 'normal') },
  yield10: { name: '10-Year Yield', area: 'makro', text: percent(1) },
  shortRate: { name: '3-Month Bill', area: 'makro', text: percent(1) },
  realYield: { name: 'Real Yield', area: 'makro', text: percent(1) },
  dollar: { name: 'US Dollar Index', area: 'makro', text: plain(1) },
  inflation: { name: 'Inflation', area: 'makro', text: percent(1) },
  sahm: { name: 'Sahm Rule', area: 'makro', text: plain(2), word: (v) => (v >= 0.5 ? 'Rezession' : 'keine Rezession') },
  copperGold: { name: 'Copper/Gold Ratio', area: 'makro', text: plain(1) },
};
const ORDER = Object.keys(FACTORS) as FactorId[];

export const lineOf = (f: FactorView, id: FactorId): FactorLine | undefined => f.lines.find((l) => l.id === id);
export const lastOf = (l: FactorLine): number => l.values[l.values.length - 1];

/** Wie selten ein solcher Stand war, in Worten; bei kurzer Geschichte leer. */
export function rankText(l: FactorLine): string {
  if (l.rank === null) return '';
  const year = l.start.slice(0, 4);
  return l.rank >= 50 ? `höher als an ${formatNumber(Math.min(99, l.rank))} % der Zeit seit ${year}` : `niedriger als an ${formatNumber(Math.min(99, 100 - l.rank))} % der Zeit seit ${year}`;
}

/** Eine Zeile je Fach-Indikator für die Karten im Überblick. */
export function factorGlances(f: FactorView | null): GlanceGroup[] {
  return (['bewertung', 'stimmung', 'makro'] as const).map((area) => ({
    id: area,
    rows: ORDER.filter((id) => FACTORS[id].area === area).flatMap((id): Glance[] => {
      const [info, line] = [FACTORS[id], f && lineOf(f, id)];
      if (!line) return [];
      const now = lastOf(line);
      const word = info.word?.(now);
      return [{ name: info.name, value: word ? `${info.text(now)} · ${word}` : info.text(now), ...(id === 'mood' ? { meter: now } : info.meter && line.rank !== null ? { meter: info.meter === 'falling' ? 100 - line.rank : line.rank } : {}) }];
    }),
  }));
}

/** Verbindet das Zeugnis der Klasse mit dem des gezeigten Werts. */
export const factorRecords = (f: FactorView | null): SignalRecord[] => (f?.records ?? []).map((r) => { const own = f!.own.find((o) => o.id === r.id); return own ? { ...r, own: { ...own, name: f!.name } } : r; });

/** Indikatoren, zu denen noch Daten fehlen, als Namen. */
export const missingNames = (f: FactorView | null): string => (f?.missing ?? []).map((id) => FACTORS[id].name).join(', ');
