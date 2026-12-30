import { InsiderSummary, ResultDates, StockForecast, StockRange } from '../../core/api/equities-api';
import { formatDay } from '../../core/charts/scales';
import { horizonName } from '../market/forecast-readings';
import { PriceRange } from '../market/price-ranges/price-ranges';
import { money } from './equity-readings';

const DAY = 864e5;
const daysTo = (day: string, today: string) => Math.round((Date.parse(day) - Date.parse(today)) / DAY);
const percent = (v: number) => `${v < 0 ? '−' : ''}${Math.abs(v).toLocaleString('de-DE', { maximumFractionDigits: 1 })}\u00a0%`;
const people = (n: number) => (n === 1 ? '1 Person' : `${n} Personen`);

/** Spannen in Euro, wo vorhanden mit der Korrektur der KI. Eine Richtung kennt die Rechnung der App nicht, die Mitte ist der heutige Kurs. */
export const stockRanges = (f: StockForecast, price: number, corrected: StockRange[] = []): PriceRange[] =>
  f.ranges.map((r) => corrected.find((c) => c.days === r.days) ?? r).map((r) => ({ days: r.days, up: null, prices: [price * (1 + r.p10 / 100), price * (1 + r.p25 / 100), price, price * (1 + r.p75 / 100), price * (1 + r.p90 / 100)] }));

export const recordRows = (f: StockForecast): { name: string; outer: string; inner: string; periods: number }[] =>
  f.records.map((r) => ({ name: horizonName(r.days, false), outer: percent(r.outer), inner: percent(r.inner), periods: r.periods }));

/** Nennt den Zeitraum, wenn die nächsten Quartalszahlen in die längste Spanne fallen. */
export function resultsAhead(f: StockForecast, results: ResultDates | null, today: string): string | null {
  if (!results?.next) return null;
  const longest = Math.max(...f.ranges.map((r) => r.days));
  return daysTo(results.next, today) <= longest ? `Um den ${formatDay(results.next)} kommen voraussichtlich Quartalszahlen. Der Kurs kann dann stärker springen, als die Spanne zeigt.` : null;
}

export interface ResultsReading { headline: string; text: string; moves: { day: string; text: string; width: number; up: boolean }[]; usual: string | null }

export function resultsReading(r: ResultDates | null, today: string): ResultsReading {
  if (!r) return { headline: 'Kein Termin ablesbar', text: 'Dieses Unternehmen kennzeichnet seine Geschäftszahlen in den Pflichtmeldungen nicht.', moves: [], usual: null };
  const top = Math.max(1, ...r.moves.map((m) => Math.abs(m.percent)));
  const moves = r.moves.map((m) => ({ day: formatDay(m.day), text: `${m.percent > 0 ? '+' : ''}${percent(m.percent)}`, width: (Math.abs(m.percent) / top) * 100, up: m.percent >= 0 }));
  const usual = r.usualMove === null || !moves.length ? null : percent(r.usualMove);
  if (!r.next) return { headline: 'Termin nicht schätzbar', text: `Zuletzt am ${formatDay(r.last)}. Die früheren Termine folgen keinem festen Muster, oder es gibt noch zu wenige.`, moves, usual };
  const left = daysTo(r.next, today);
  const when = left > 1 ? `in ${left} Tagen` : left === 1 ? 'morgen' : 'jeden Tag möglich';
  const off = r.offDays === 0 ? 'Bisher traf diese Schätzung genau' : `Bisher lag diese Schätzung höchstens ${r.offDays} ${r.offDays === 1 ? 'Tag' : 'Tage'} daneben`;
  return { headline: `um den ${formatDay(r.next)}`, text: `Voraussichtlich ${when}, geschätzt aus dem Termin des Vorjahres. ${off} (${r.checked} Termine geprüft).`, moves, usual };
}

export interface InsiderReading { headline: string; good: boolean; text: string; buys: { day: string; role: string; amount: string }[]; gaps: string | null }

export function insiderReading(i: InsiderSummary): InsiderReading {
  const planned = i.plannedSoldUsd > 0 ? `, davon ${money(i.plannedSoldUsd, 'USD')} lange vorher geplant` : '';
  const sales = i.sellers === 0 ? 'Verkauft hat niemand.' : `Verkauft haben ${people(i.sellers)}${i.soldUsd > 0 ? ` für ${money(i.soldUsd, 'USD')}` : ''}${planned}. Das hat oft private Gründe und sagt wenig.`;
  const gaps = [i.skipped > 0 && `${i.skipped} Meldungen wurden nicht gelesen.`, i.unpriced > 0 && `Bei ${i.unpriced} Geschäften fehlt der Preis, sie stecken nicht in der Summe.`].filter(Boolean).join(' ');
  return {
    headline: i.buyers === 0 ? 'Keine Käufe' : `${people(i.buyers)} ${i.buyers === 1 ? 'kaufte' : 'kauften'}${i.boughtUsd > 0 ? ` für ${money(i.boughtUsd, 'USD')}` : ''}`, good: i.buyers > 0,
    text: `${i.buyers === 0 ? 'In den letzten sechs Monaten kaufte niemand aus der Führung aus eigenem Antrieb am Markt. Das ist der Normalfall. ' : ''}${sales}`,
    buys: i.buys.map((b) => ({ day: formatDay(b.day), role: b.role || 'Führung', amount: b.usd === null ? 'Preis fehlt' : money(b.usd, 'USD') })), gaps: gaps || null,
  };
}
