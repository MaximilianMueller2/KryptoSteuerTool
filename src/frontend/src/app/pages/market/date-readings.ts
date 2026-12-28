import { CalendarDate, EventKind } from '../../core/api/market-api';
import { daysBetween, formatDay } from '../../core/charts/scales';

const ZONE = 'Europe/Berlin';
const time = new Intl.DateTimeFormat('de-DE', { timeZone: ZONE, hour: '2-digit', minute: '2-digit' });
const isoDay = new Intl.DateTimeFormat('sv-SE', { timeZone: ZONE });
const month = new Intl.DateTimeFormat('de-DE', { timeZone: 'UTC', month: 'short' });
const weekday = new Intl.DateTimeFormat('de-DE', { timeZone: 'UTC', weekday: 'long' });

/** Heutiger Tag in Deutschland als JJJJ-MM-TT. */
export const berlinDay = (now: Date): string => isoDay.format(now);

/** „heute“, „morgen“, „in 9 Tagen“, ab acht Wochen „in 5 Monaten“. */
export function untilText(day: string, today: string): string {
  const days = daysBetween(today, day);
  if (days <= 0) return 'heute';
  if (days === 1) return 'morgen';
  return days < 56 ? `in ${days} Tagen` : `in ${Math.round(days / 30.4)} Monaten`;
}

/** „Freitag, 14:30 Uhr“; ohne feste Uhrzeit nur der Wochentag. */
export const whenText = (d: CalendarDate): string => weekday.format(new Date(d.day)) + (d.atUtc ? `, ${time.format(new Date(d.atUtc))} Uhr` : '');

export interface DateRow { id: string; name: string; about: string; dayOfMonth: string; month: string; until: string; when: string; soon: boolean; later: string; source: string; url: string }

/** Zeilen für die Termine, die mindestens einen der Werte betreffen; der nächste steht oben. */
export const dateRows = (kinds: EventKind[], assets: string[], today: string): DateRow[] => kinds.filter((k) => k.next.length > 0 && k.assets.some((a) => assets.includes(a))).map((k) => {
  const [first, ...later] = k.next;
  return {
    id: k.id, name: k.name, about: k.about, dayOfMonth: String(Number(first.day.slice(8))), month: month.format(new Date(first.day)), until: untilText(first.day, today), when: whenText(first),
    soon: daysBetween(today, first.day) <= 7, later: later.map((d) => formatDay(d.day)).join(', '), source: k.source, url: k.url,
  };
});
