import { ResultDates, StockInfluence } from '../../core/api/equities-api';
import { formatDay } from '../../core/charts/scales';

const number = (v: number) => Math.abs(v).toLocaleString('de-DE', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const signed = (v: number) => `${v >= 0.05 ? '+' : v <= -0.05 ? '−' : ''}${number(v)}\u00a0%`;

export interface Share { id: 'market' | 'tech' | 'own'; label: string; share: number; text: string }
export interface OwnDayReading { day: string; text: string; market: string; reason: string }
export interface ForcesReading { headline: string; shares: Share[]; beta: string; recent: string; days: OwnDayReading[]; period: string }

const HEADLINES = { market: 'Vor allem der Gesamtmarkt', tech: 'Vor allem Technologie-Aktien', own: 'Vor allem die Firma und ihre Branche' } as const;

export function forcesReading(i: StockInfluence): ForcesReading {
  const [market, tech] = [Math.round(i.market), Math.round(i.tech)];
  const share = (id: Share['id'], label: string, value: number): Share => ({ id, label, share: value, text: `${value}\u00a0%` });
  // Der Rest füllt auf hundert auf, damit gerundete Anteile zusammenpassen.
  const shares = [share('market', 'Gesamtmarkt (S&P 500)', market), share('tech', 'Zusätzlich: Technologie-Aktien', tech), share('own', 'Firma und Branche', 100 - market - tech)];
  const beta = Math.abs(i.beta) < 0.05 ? 'Vom S&P 500 hing die Aktie kaum ab.'
    : `Bewegte sich der S&P 500 um 1\u00a0%, ging die Aktie im Schnitt um ${number(i.beta)}\u00a0% ${i.beta > 0 ? 'mit' : 'in die Gegenrichtung'}.`;
  return {
    headline: HEADLINES[shares.reduce((a, b) => (b.share > a.share ? b : a)).id], shares, beta,
    recent: `Seit dem ${formatDay(i.recent.from)}: ${signed(i.recent.percent)}. Der Gesamtmarkt allein erklärt ${signed(i.recent.market)}.`,
    days: i.ownDays.map((d) => ({ day: formatDay(d.day), text: signed(d.percent), market: signed(d.market), reason: d.results ? 'nach Quartalszahlen' : 'Anlass hier nicht bekannt' })),
    period: `Gemessen an ${i.days} Handelstagen vom ${formatDay(i.from)} bis ${formatDay(i.through)}.`,
  };
}

/** Was ein Muster im Chart überholen kann: der Gesamtmarkt und anstehende Quartalszahlen. */
export function chartContext(i: StockInfluence | null, r: ResultDates | null): string | null {
  const parts = [];
  if (i) parts.push(`${Math.round(i.market)}\u00a0% der Bewegung kamen zuletzt vom Gesamtmarkt, davon weiß ein Muster nichts.`);
  if (r?.next) {
    const after = r.moves.length ? r.moves.reduce((n, m) => n + Math.abs(m.percent), 0) / r.moves.length : null;
    const usual = r.usualMove === null ? '' : `, sonst um ${number(r.usualMove)}\u00a0%`;
    parts.push(`Um den ${formatDay(r.next)} kommen voraussichtlich Quartalszahlen.${after === null ? '' : ` Danach bewegte sich der Kurs zuletzt im Schnitt um ${number(after)}\u00a0%${usual}.`}`);
  }
  return parts.length ? parts.join(' ') : null;
}
