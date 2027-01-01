import { IndicatorId, IndicatorView, LaterReturns } from '../../core/api/indicator-api';
import { formatDay, formatNumber, formatPercent } from '../../core/charts/scales';
import { ChartArea, ChartGuide, ChartLine } from '../../core/charts/time-chart/time-chart';
import { signedPercent } from '../market/worlds';
import { bandWord, calmText, crossSince, lastClose, latest, rsiWord, standing, valueText } from './value-readings';

/** Ein Schaubild samt Lage in einem Satz. `signals`: Indikatoren, deren Zeugnis dazugehört. */
export interface ValueChart {
  id: string; view: 'trend' | 'momentum' | 'bewertung' | 'stimmung' | 'makro'; heading: string; reading: string; help: string; signals: string[];
  lines: ChartLine[]; areas?: ChartArea[]; guides?: ChartGuide[]; domain?: [number, number]; log?: boolean; days: number | null; format: (v: number) => string; note?: string;
  /** Die erste Linie ist ein Kurs und lässt sich auch als Kerzen zeigen. */
  price?: boolean;
  /** Eigener Beginn, wenn die Reihe nicht zum Kurs gehört. */
  start?: string; source?: { provider: string; website: string }; later?: LaterReturns;
}

const YEAR = 365;

/** Ein Wert je Kalendertag; über Wochenenden und Monate gilt der letzte weiter. */
export function spread(v: IndicatorView, values: readonly (number | null)[] | undefined): (number | null)[] {
  if (!values?.length) return [];
  const last = v.days[v.days.length - 1];
  // Ein Monatsmittel gilt bis zum Ende seines Monats.
  const result = new Array<number | null>(last + (v.monthly ? 28 : 1)).fill(null);
  v.days.forEach((day, i) => result.fill(values[i], day, v.days[i + 1] ?? result.length));
  return result;
}

const has = (v: IndicatorView, id: IndicatorId): boolean => v.lines[id]?.some((x) => x !== null) ?? false;

/** Alle Schaubilder, für die es genug Geschichte gibt. */
export function chartsOf(v: IndicatorView): ValueChart[] {
  const line = (name: string, id: IndicatorId, color: string, more: Partial<ChartLine> = {}): ChartLine => ({ name, color, values: spread(v, v.lines[id]), ...more });
  const price: ChartLine = { name: v.name, color: 'var(--ks-price)', values: spread(v, v.closes), width: 1.5 };
  const now = (id: IndicatorId) => latest(v, id);
  const money = (x: number) => valueText(v, x);
  const percent = (x: number) => signedPercent(x)!;
  /** Fonds und Punktestände haben keinen Preis, der etwas aussagt. */
  const note = v.unit === null ? 'Der letzte Kurs ist auf 100 gesetzt, Ausschüttungen sind eingerechnet.' : undefined;
  const all: (ValueChart | false)[] = [
    has(v, v.monthly ? 'month10' : 'ma50') && {
      id: 'ma', price: true, view: 'trend', heading: 'Moving Averages', reading: averageReading(v), signals: ['ma200', 'ma50', 'week200', 'month10'], log: true, days: v.monthly ? 10 * YEAR : 4 * YEAR, format: money, note,
      lines: [price, ...([['50-Day MA', 'ma50', 'var(--ks-c1)'], ['200-Day MA', 'ma200', 'var(--ks-c2)'], ['200-Week MA', 'week200', 'var(--ks-c4)'], ['10-Month MA', 'month10', 'var(--ks-c2)']] as const).filter(([, id]) => has(v, id)).map(([name, id, color]) => line(name, id, color))],
      help: 'Ein Moving Average (MA) ist der Durchschnitt der letzten Kurse. Liegt der Kurs darüber, zeigt der Trend nach oben, darunter nach unten. Kreuzt der 50-Day MA den 200-Day MA nach oben, heißt das Golden Cross, nach unten Death Cross. Das bestätigt einen Trend erst, wenn er schon eine Weile läuft: Wer danach handelt, begrenzt lange Verluste, kauft und verkauft aber oft zu spät. „200 Tage“ sind Handelstage.',
    },
    has(v, 'momentum') && {
      id: 'momentum', view: 'trend', heading: '12-Month Momentum', reading: now('momentum') === null ? '' : `In zwölf Monaten ${percent(now('momentum')!)}.`, signals: ['momentum'], days: 10 * YEAR, format: percent,
      lines: [line('Veränderung in 12 Monaten', 'momentum', 'var(--ks-c1)')], guides: [{ name: 'unverändert', value: 0 }],
      help: 'Veränderung des Kurses gegenüber dem Stand vor einem Jahr. Viele Anleger setzen darauf, dass Gewinner weiter gewinnen. Das Zeugnis darüber zeigt, ob das hier so war.',
    },
    has(v, 'relative') && {
      id: 'relative', view: 'trend', heading: 'Relative Strength', reading: relativeReading(v), signals: ['relative'], days: 4 * YEAR, format: percent,
      lines: [line(`gegen ${v.compared}`, 'relative', 'var(--ks-c1)')], guides: [{ name: 'gleich stark', value: 0 }],
      help: `Um so viel Prozent lief dieser Wert in den letzten 90 Tagen besser oder schlechter als ${v.compared}. Über null ist er stärker als der Vergleich, auch wenn beide fallen.`,
    },
    has(v, 'rsi') && {
      id: 'rsi', view: 'momentum', heading: 'RSI', reading: rsiReading(v), signals: ['rsi', 'weekRsi'], days: YEAR, format: (x) => formatNumber(x), domain: [0, 100],
      lines: [line('RSI (14 Tage)', 'rsi', 'var(--ks-c1)'), line('Weekly RSI (14 Wochen)', 'weekRsi', 'var(--ks-c2)')], guides: [{ name: 'überkauft', value: 70 }, { name: 'überverkauft', value: 30 }],
      help: 'Der Relative Strength Index misst, ob zuletzt eher Gewinne oder Verluste überwogen: 0 heißt nur Verluste, 100 nur Gewinne. Unter 30 gilt ein Kurs als überverkauft, über 70 als überkauft. In einem starken Trend bleibt er aber oft monatelang an einem Rand.',
    },
    has(v, 'macd') && {
      id: 'macd', view: 'momentum', heading: 'MACD', reading: macdReading(v), signals: ['macd'], days: YEAR, format: (x) => formatPercent(x, 2).replace('-', '−'),
      lines: [line('MACD', 'macd', 'var(--ks-c1)'), line('Signallinie', 'macdSignal', 'var(--ks-c2)')], guides: [{ name: 'null', value: 0 }],
      help: 'Abstand zwischen einem schnellen und einem langsamen Durchschnitt (12 und 26 Tage), hier in Prozent des Kurses. Liegt der MACD über seiner Signallinie (Durchschnitt aus 9 Tagen), nimmt der Schwung zu. Er wechselt oft die Seite und sagt wenig über die nächsten Monate.',
    },
    has(v, 'bandUpper') && {
      id: 'bands', price: true, view: 'momentum', heading: 'Bollinger Bands', reading: bandReading(v), signals: ['bandPosition'], days: YEAR, format: money, note,
      lines: [price], areas: [{ name: 'Band', color: 'color-mix(in srgb, var(--ks-c1) 30%, transparent)', lower: spread(v, v.lines.bandLower), upper: spread(v, v.lines.bandUpper) }],
      help: 'Das Band liegt zwei übliche Schwankungen über und unter dem Durchschnitt der letzten 20 Tage. Ist es eng, war der Kurs ruhig. Verlässt der Kurs das Band, war die Bewegung ungewöhnlich stark; das kann eine Übertreibung sein oder der Beginn eines Trends.',
    },
    has(v, 'mayer') && {
      id: 'mayer', view: 'bewertung', heading: 'Mayer Multiple', reading: mayerReading(v), signals: ['mayer'], days: 10 * YEAR, format: (x) => formatNumber(x, 2),
      lines: [line('Mayer Multiple', 'mayer', 'var(--ks-c1)')], guides: [{ name: 'am 200-Day MA', value: 1 }],
      help: 'Kurs geteilt durch den 200-Day MA. 1 heißt: genau am Durchschnitt; 0,8 heißt: 20 % darunter. Er zeigt, wie weit sich der Kurs von seinem langfristigen Trend entfernt hat.',
    },
    has(v, 'drawdown') && {
      id: 'drawdown', view: 'bewertung', heading: 'Drawdown', reading: drawdownReading(v), signals: ['drawdown'], days: null, format: percent,
      lines: [line('Abstand zum Jahreshoch', 'drawdown', 'var(--ks-low)')], guides: [{ name: 'am Hoch', value: 0 }],
      help: 'Abstand zum höchsten Schlusskurs der letzten zwölf Monate. Tiefe Rückschläge waren im Nachhinein oft gute Zeitpunkte zum Kaufen, fühlten sich aber nie so an, und der Kurs fiel danach meist erst noch weiter.',
    },
    has(v, 'volatility') && {
      id: 'volatility', view: 'bewertung', heading: 'Volatility', reading: volatilityReading(v), signals: [], days: 10 * YEAR, format: (x) => formatPercent(x, 0),
      lines: [line('Schwankung der letzten 30 Handelstage', 'volatility', 'var(--ks-c1)')],
      help: 'Wie stark der Kurs zuletzt schwankte, auf ein Jahr hochgerechnet. 15 % heißt: In zwei von drei Jahren läge die Veränderung etwa zwischen minus und plus 15 Prozentpunkten um den Durchschnitt. Die Schwankung sagt nichts über die Richtung, deshalb gibt es hier kein Zeugnis.',
    },
  ];
  return all.filter((c): c is ValueChart => !!c);
}

const distance = (v: IndicatorView, id: IndicatorId): number | null => { const m = latest(v, id); return m === null ? null : (lastClose(v) / m - 1) * 100; };
const place = (d: number, name: string): string => `${formatNumber(Math.abs(d), 1)} % ${d >= 0 ? 'über' : 'unter'} dem ${name}`;

function averageReading(v: IndicatorView): string {
  if (v.monthly) { const d = distance(v, 'month10'); return d === null ? '' : `Der Kurs liegt ${place(d, 'Schnitt der letzten zehn Monate')}.`; }
  const parts = ([['200-Day MA', 'ma200'], ['200-Week MA', 'week200']] as const).flatMap(([name, id]) => { const d = distance(v, id); return d === null ? [] : [place(d, name)]; });
  const cross = crossSince(v);
  return `${parts.length ? `Der Kurs liegt ${parts.join(' und ')}.` : 'Für den 200-Day MA reicht die Geschichte noch nicht.'}${cross?.day ? ` ${cross.golden ? 'Golden Cross' : 'Death Cross'} seit ${formatDay(cross.day)}.` : ''}`;
}

function relativeReading(v: IndicatorView): string {
  const now = latest(v, 'relative');
  return now === null ? '' : `In 90 Tagen ${formatNumber(Math.abs(now), 1)} % ${now >= 0 ? 'besser' : 'schlechter'} als ${v.compared}.`;
}

function rsiReading(v: IndicatorView): string {
  const [day, week] = [latest(v, 'rsi'), latest(v, 'weekRsi')];
  return [day === null ? '' : `RSI ${formatNumber(day)}: ${rsiWord(day)}.`, week === null ? '' : `Weekly RSI ${formatNumber(week)}: ${rsiWord(week)}.`].join(' ').trim();
}

function macdReading(v: IndicatorView): string {
  const [line, signal] = [latest(v, 'macd'), latest(v, 'macdSignal')];
  return line === null || signal === null ? '' : line > signal ? 'Der MACD liegt über seiner Signallinie: Der Schwung nimmt zu.' : 'Der MACD liegt unter seiner Signallinie: Der Schwung lässt nach.';
}

function bandReading(v: IndicatorView): string {
  const now = latest(v, 'bandPosition');
  if (now === null) return '';
  return now < 0 ? 'Der Kurs ist unten aus dem Band gefallen: ein ungewöhnlich starker Rückgang.' : now > 100 ? 'Der Kurs ist oben aus dem Band gestiegen: ein ungewöhnlich starker Anstieg.' : `Der Kurs liegt im Band (${bandWord(now)}), also im üblichen Rahmen.`;
}

function mayerReading(v: IndicatorView): string {
  const [now, share] = [latest(v, 'mayer'), standing(v.lines.mayer)];
  return now === null ? '' : `Heute ${formatNumber(now, 2)}.${share === null ? '' : ` An ${formatNumber(share)} % aller Tage stand er niedriger.`}`;
}

function drawdownReading(v: IndicatorView): string {
  const now = latest(v, 'drawdown');
  return now === null ? '' : now > -0.05 ? 'Der Kurs steht am höchsten Stand der letzten zwölf Monate.' : `Der Kurs liegt ${formatNumber(-now, 1)} % unter dem Hoch der letzten zwölf Monate.`;
}

function volatilityReading(v: IndicatorView): string {
  const [now, calm] = [latest(v, 'volatility'), calmText(v)];
  return now === null ? '' : `Zuletzt ${formatPercent(now, 0)} aufs Jahr gerechnet${calm ? `, ${calm}` : ''}.`;
}
