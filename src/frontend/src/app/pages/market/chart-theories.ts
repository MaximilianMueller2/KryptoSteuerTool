import { ChartPattern, ChartStudy, ChartView, StudyRow } from '../../core/api/chart-api';
import { PriceUnit, formatNumber, priceIn } from '../../core/charts/scales';
import { PATTERNS, TRENDS, isOpen, lastClosed, patternKey, studyRow } from './chart-readings';

/** Macht aus allen Funden einer Zeitebene wenige mögliche Fortsetzungen. Reine Funktionen. */

/** Eine mögliche Fortsetzung des Kurses. */
export interface Theory {
  key: string; up: boolean; name: string; about: string;
  /** Läuft schon; sonst gilt sie erst mit einem Schlusskurs jenseits von `via`. */
  running: boolean;
  via: number | null; target: number | null;
  /** Kurs, ab dem die Theorie hinfällig ist. */
  stop: number | null;
  record: StudyRow | null; pattern: ChartPattern | null; isZone: boolean;
}

/** Mehr Karten wären kein Überblick mehr. */
const MOST = 4;
/** Zonen, die so viele Kerzen zurückliegen, sagen nichts mehr über die nächsten. */
const ZONE_AGE = 30;

/** Alle Theorien, wichtigste zuerst. */
export function theories(view: ChartView, study: ChartStudy | null): Theory[] {
  const all = [...patterns(view, study), ...zones(view), ...trend(view)];
  for (const up of [true, false]) if (!all.some((t) => t.up === up)) all.push(...breakout(view, up));
  // Innerhalb von „läuft“ und „wartet“ bleiben Muster vor Zone und Trend.
  return [...all.filter((t) => t.running), ...all.filter((t) => !t.running)];
}

/** Höchstens vier, aber keine Richtung fällt weg. */
export function shortList(sorted: Theory[]): Theory[] {
  const shown = sorted.slice(0, MOST);
  if (shown.length === MOST && shown.every((t) => t.up === shown[0].up)) {
    const other = sorted.find((t) => t.up !== shown[0].up);
    if (other) shown[MOST - 1] = other;
  }
  return shown;
}

function patterns(view: ChartView, study: ChartStudy | null): Theory[] {
  const found = [...view.patterns].filter(isOpen).reverse().flatMap((p): Theory[] => {
    const of = (up: boolean, via: number | null, target: number | null, stop: number | null): Theory => ({
      key: `${patternKey(p)}|${up}`, up, name: PATTERNS[p.id].name, about: PATTERNS[p.id].about, running: p.state === 'Active', via, target, stop, record: studyRow(study, view.timeframe, p.id, up), pattern: p, isZone: false,
    });
    if (p.up !== null) return [of(p.up, p.state === 'Active' ? null : p.trigger, p.target, p.stop)];
    // Offene Richtung: Beide Linien sind eine mögliche Ausbruchstelle, das Ziel ist die Höhe des Musters.
    const [upper, lower] = p.outline;
    if (!upper?.length || !lower?.length) return [];
    const [top, low] = [upper.at(-1)!.price, lower.at(-1)!.price];
    const height = Math.max(upper[0].price / lower[0].price, top / low);
    return [of(true, top, top * height, low), of(false, low, low / height, top)];
  });
  // Dasselbe Muster in dieselbe Richtung einmal, das jüngste.
  return found.filter((t, i) => found.findIndex((o) => o.name === t.name && o.up === t.up) === i);
}

function zones(view: ChartView): Theory[] {
  const last = lastClosed(view);
  return [false, true].flatMap((isTop) => {
    const z = [...view.zones].reverse().find((o) => o.isTop === isTop && o.broken === null && last - o.to <= ZONE_AGE);
    if (!z) return [];
    const info = PATTERNS[isTop ? 'TopZone' : 'BottomZone'];
    return [{ key: `zone|${isTop}|${z.from}`, up: !isTop, ...info, running: true, via: null, target: marks(view, !isTop, view.price, 2)[0] ?? null, stop: isTop ? z.high : z.low, record: null, pattern: null, isZone: true }];
  });
}

function trend(view: ChartView): Theory[] {
  const t = view.trend;
  if (t.state === 'Mixed' || t.broken) return [];
  const up = t.state === 'Up';
  return [{ key: `trend|${up}`, up, name: TRENDS[t.state].name, about: `Der Trend setzt sich fort: ${TRENDS[t.state].about}.`, running: true, via: null, target: marks(view, up, view.price, 2)[0] ?? null, stop: t.breakAt, record: null, pattern: null, isZone: false }];
}

/** Fehlt für eine Richtung jeder Fund, zählt die nächste Stelle, an der der Kurs schon einmal drehte. */
function breakout(view: ChartView, up: boolean): Theory[] {
  const via = marks(view, up, view.price, 0.5)[0];
  if (via === undefined) return [];
  return [{ key: `break|${up}`, up, name: up ? 'Resistance bricht' : 'Support bricht', about: 'Kein Muster: An diesen Kursen drehte der Markt schon einmal.', running: false, via, target: marks(view, up, via, 2)[0] ?? null, stop: null, record: null, pattern: null, isZone: false }];
}

/** Frühere Wendepunkte jenseits von `price`, nächste zuerst; der Mindestabstand zählt in üblichen Kerzenhöhen. */
function marks(view: ChartView, up: boolean, price: number, distance: number): number[] {
  const { high, low } = view.candles;
  const recent = high.slice(-50).map((h, i) => h / low.slice(-50)[i] - 1);
  const away = (recent.reduce((a, b) => a + b, 0) / recent.length) * distance;
  return [...view.levels, ...view.swings].map((m) => m.price).filter((m) => (up ? m >= price * (1 + away) : m <= price * (1 - away))).sort((a, b) => (up ? a - b : b - a));
}

export interface ChartGlance { word: string; tone: 'good' | 'neutral' | 'bad'; text: string }

/** Die Lage in einem Wort und einem Satz. Es zählt alles, was schon läuft, auch wenn es keine Karte bekommt. */
export function chartGlance(view: ChartView, list: Theory[]): ChartGlance {
  const formatPrice = priceIn(view.unit);
  const running = list.filter((t) => t.running);
  const score = running.reduce((s, t) => s + (t.up ? 1 : -1), 0);
  if (score === 0) {
    const [over, under] = [edge(view, list, true), edge(view, list, false)];
    const ends = [over && `über ${formatPrice(over)}`, under && `unter ${formatPrice(under)}`].filter(Boolean).join(' oder ');
    return { word: 'Unklar', tone: 'neutral', text: `${running.length ? 'Die Zeichen widersprechen sich.' : 'Gerade gibt nichts die Richtung vor.'}${ends ? ` Klarer wird es ${ends}.` : ''}` };
  }
  const up = score > 0;
  const lead = running.filter((t) => t.up === up);
  const names = lead.map((t) => t.name);
  const against = running.filter((t) => t.up !== up).map((t) => t.name);
  const join = (list: string[]) => (list.length > 1 ? `${list.slice(0, -1).join(', ')} und ${list.at(-1)}` : list[0]);
  const stops = lead.flatMap((t) => t.stop ?? []);
  const until = stops.length ? ` Das gilt, solange der Kurs ${up ? 'über' : 'unter'} ${formatPrice(up ? Math.max(...stops) : Math.min(...stops))} bleibt.` : '';
  return { word: up ? 'Eher bullish' : 'Eher bearish', tone: up ? 'good' : 'bad', text: `${join(names)} ${names.length > 1 ? 'laufen' : 'läuft'}${against.length ? `, dagegen spricht: ${join(against)}` : ''}.${until}` };
}

/** Nächster Kurs über oder unter dem heutigen, an dem eine Theorie beginnt oder endet. */
function edge(view: ChartView, list: Theory[], above: boolean): number | null {
  const prices = list.flatMap((t) => [t.via, t.running ? t.stop : null]).filter((p): p is number => p !== null && (above ? p > view.price : p < view.price));
  return prices.length ? (above ? Math.min(...prices) : Math.max(...prices)) : null;
}

export function theoryReading(t: Theory, unit: PriceUnit = 'usd'): { state: string; rate: string } {
  const formatPrice = priceIn(unit);
  const r = t.record;
  return {
    state: t.running ? 'läuft' : `erst ${t.up ? 'über' : 'unter'} ${formatPrice(t.via!)}`,
    rate: !t.pattern ? '' : !r || r.verdict === 'few' || r.cases === 0 ? 'Zu wenige frühere Fälle für eine Trefferquote.'
      : `Ging früher in ${formatNumber((r.right / r.cases) * 100)}\u00a0% der Fälle auf, zufällige Einstiege in ${formatNumber(r.usual * 100)}\u00a0%.`,
  };
}
