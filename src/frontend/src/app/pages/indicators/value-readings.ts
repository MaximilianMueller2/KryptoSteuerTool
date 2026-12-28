import { FactorView, IndicatorId, IndicatorView, SignalRecord } from '../../core/api/indicator-api';
import { formatDay, formatNumber, formatPercent, formatPrice, addDays } from '../../core/charts/scales';
import type { ClassId } from '../../core/navigation/areas';
import { PageView, grouped } from '../../core/navigation/current-view';
import { signedPercent } from '../market/worlds';
import { monthStats, yearRows } from '../bitcoin/returns';
import { Glance, GlanceGroup } from '../bitcoin/indicator-glance';
import { factorGlances } from './factor-readings';

/** Ansichten eines Werts; Monatswerte kennen keinen kurzfristigen Schwung, Coins keine Fach-Indikatoren. */
export const viewsOf = (monthly: boolean, kind: ClassId = 'crypto'): PageView[] => [
  ...grouped('Überblick', [
    { id: 'ueberblick', label: 'Überblick' },
    { id: 'bilanz', label: 'Track Record', question: 'Welche dieser Signale halfen früher wirklich, und welche nicht?' },
  ]),
  ...grouped('Bewertung', [{ id: 'bewertung', label: 'Valuation & Risk', question: 'Ist der Kurs gemessen an seiner Geschichte hoch oder tief, und wie stark schwankt er?' }], 'Ist der Kurs gemessen an seiner Geschichte hoch oder tief, und wie stark schwankt er?'),
  ...grouped('Trend', [
    { id: 'trend', label: 'Trend', question: 'Zeigt die Richtung nach oben oder unten?' },
    ...(monthly ? [] : [{ id: 'momentum', label: 'Momentum', question: 'Wie viel Schwung steckt gerade darin, und ist er übertrieben?' }]),
    ...(kind === 'crypto' ? [] : [{ id: 'muster', label: 'Patterns & Structure', question: 'Welche Muster erkennt die App gerade in den Kerzen, und half das früher?' }]),
    { id: 'monate', label: kind === 'crypto' ? 'Monthly Returns' : 'Seasonality', question: 'Welche Monate liefen früher gut?' },
  ]),
  ...grouped('Stimmung & Umfeld', kind === 'crypto' ? [] : [
    { id: 'stimmung', label: 'Sentiment', question: kind === 'stocks' ? 'Wie ängstlich oder gierig sind die Anleger?' : 'Worauf setzen die großen Spekulanten, und wie nervös ist der Markt?' },
    { id: 'makro', label: 'Macro', question: kind === 'stocks' ? 'Was machen Zinsen, Inflation und Arbeitsmarkt?' : 'Was machen Zinsen, US-Dollar und Inflation?' },
  ]),
];

/** Letzter Wert eines Indikators; `null`, solange die Vorgeschichte fehlt. */
export const latest = (v: IndicatorView, id: IndicatorId): number | null => v.lines[id]?.at(-1) ?? null;
export const lastClose = (v: IndicatorView): number => v.closes[v.closes.length - 1];
export const lastDay = (v: IndicatorView): string => addDays(v.start, v.days[v.days.length - 1]);

/** Anteil der Tage mit einem niedrigeren Wert, 0 bis 100. */
export function standing(values: readonly (number | null)[] | undefined): number | null {
  const known = (values ?? []).filter((v): v is number => v !== null);
  const now = values?.at(-1);
  return known.length < 250 || now === null || now === undefined ? null : (known.filter((v) => v < now).length / known.length) * 100;
}

/** Kurs in seiner Einheit; ein Index steht heute bei 100. */
export function valueText(v: IndicatorView, price: number): string {
  if (v.currency === 'USD') return v.unit === null ? formatNumber(price, 1) : formatPrice(price);
  return v.unit === null ? formatNumber(price, 1) : `${formatNumber(price, price >= 1000 ? 0 : 2)} €`;
}

const side = (above: boolean) => ({ arrow: above ? 'up' : 'down', tone: above ? 'good' : 'bad' }) as const;

/** Lage des RSI nach den üblichen Grenzen. */
export const rsiWord = (v: number): string => (v < 30 ? 'überverkauft' : v > 70 ? 'überkauft' : 'neutral');
export const bandWord = (v: number): string => (v < 0 ? 'darunter' : v > 100 ? 'darüber' : v < 33 ? 'unteres Drittel' : v > 67 ? 'oberes Drittel' : 'Mitte');

/** Seit wann der 50-Day MA auf dieser Seite des 200-Day MA liegt. */
export function crossSince(v: IndicatorView): { golden: boolean; day: string | null } | null {
  const [fast, slow] = [v.lines.ma50 ?? [], v.lines.ma200 ?? []];
  const golden = (i: number): boolean | null => (fast[i] == null || slow[i] == null ? null : fast[i]! > slow[i]!);
  let i = fast.length - 1;
  const now = golden(i);
  if (now === null) return null;
  while (i > 0 && golden(i - 1) === now) i--;
  return { golden: now, day: golden(i - 1) === null || i === 0 ? null : addDays(v.start, v.days[i]) };
}

function trendRows(v: IndicatorView): Glance[] {
  const rows: Glance[] = [];
  for (const [name, id] of [['50-Day MA', 'ma50'], ['200-Day MA', 'ma200'], ['200-Week MA', 'week200'], ['10-Month MA', 'month10']] as const) {
    const now = latest(v, id);
    if (now) rows.push({ name, value: signedPercent((lastClose(v) / now - 1) * 100)!, ...side(lastClose(v) >= now) });
  }
  const cross = crossSince(v);
  if (cross) rows.push({ name: cross.golden ? 'Golden Cross' : 'Death Cross', value: cross.day ? `seit ${formatDay(cross.day)}` : 'schon lange', ...side(cross.golden) });
  const year = latest(v, 'momentum');
  if (year !== null) rows.push({ name: '12-Month Momentum', value: signedPercent(year)!, ...side(year >= 0) });
  const relative = latest(v, 'relative');
  if (relative !== null) rows.push({ name: 'Relative Strength', note: `90 Tage gegen ${v.compared}`, value: signedPercent(relative)!, ...side(relative >= 0) });
  return rows;
}

function momentumRows(v: IndicatorView): Glance[] {
  const rows: Glance[] = [];
  for (const [name, id] of [['RSI', 'rsi'], ['Weekly RSI', 'weekRsi']] as const) {
    const now = latest(v, id);
    if (now !== null) rows.push({ name, value: `${formatNumber(now)} · ${rsiWord(now)}`, meter: now });
  }
  const [macd, signal] = [latest(v, 'macd'), latest(v, 'macdSignal')];
  if (macd !== null && signal !== null) rows.push({ name: 'MACD', value: macd > signal ? 'nimmt zu' : 'lässt nach', ...side(macd > signal) });
  const band = latest(v, 'bandPosition');
  if (band !== null) rows.push({ name: 'Bollinger Bands', value: bandWord(band), meter: Math.min(100, Math.max(0, band)) });
  return rows;
}

function riskRows(v: IndicatorView): Glance[] {
  const rows: Glance[] = [];
  const mayer = latest(v, 'mayer');
  if (mayer !== null) rows.push({ name: 'Mayer Multiple', value: formatNumber(mayer, 2), meter: standing(v.lines.mayer) ?? undefined });
  const drop = latest(v, 'drawdown');
  if (drop !== null) rows.push({ name: 'Drawdown', note: 'Abstand zum Jahreshoch', value: drop > -0.05 ? 'am Hoch' : signedPercent(drop)! });
  const swing = latest(v, 'volatility');
  if (swing !== null) rows.push({ name: 'Volatility', note: calmText(v) ?? undefined, value: formatPercent(swing, 0) });
  return rows;
}

/** Wie unruhig der Kurs gemessen an seiner eigenen Geschichte ist. */
export function calmText(v: IndicatorView): string | null {
  const share = standing(v.lines.volatility);
  return share === null ? null : share < 33 ? 'ruhiger als sonst' : share > 67 ? 'unruhiger als sonst' : 'so unruhig wie üblich';
}

const MONTHS = ['Januar', 'Februar', 'März', 'April', 'Mai', 'Juni', 'Juli', 'August', 'September', 'Oktober', 'November', 'Dezember'];

function monthRows(v: IndicatorView): Glance[] {
  const now = v.months.at(-1);
  const stat = now && monthStats(yearRows(v.months, 'all'))[now.month - 1];
  if (!now || !stat) return [];
  return [
    { name: `${MONTHS[now.month - 1]} ${now.running ? 'bisher' : now.year}`, value: signedPercent(now.change * 100)!, ...side(now.change >= 0) },
    { name: `${MONTHS[now.month - 1]} im Schnitt`, note: `im Plus in ${stat.up} von ${stat.count} Jahren`, value: signedPercent(stat.mean * 100)!, ...side(stat.mean >= 0) },
  ];
}

const recordRows = (records: readonly SignalRecord[]): Glance[] =>
  (records.length ? ([['Half in beiden Zeiträumen', 'Helped'], ['Uneinheitlich', 'Mixed'], ['Half nicht', 'Useless']] as const).map(([name, id]) => ({ name, value: `${records.filter((r) => r.verdict === id).length} von ${records.length}` })) : []);

/** Jeder Indikator in einer Zeile, geordnet nach den Ansichten der Seite. */
export const valueGlances = (v: IndicatorView, records: readonly SignalRecord[], factors: FactorView | null = null): GlanceGroup[] => {
  const [valuation, ...around] = factorGlances(factors);
  return [{ id: 'trend', rows: trendRows(v) }, { id: 'momentum', rows: momentumRows(v) }, { id: 'bewertung', rows: [...valuation.rows, ...riskRows(v)] }, ...around, { id: 'monate', rows: monthRows(v) }, { id: 'bilanz', rows: recordRows(records) }];
};
