import { MixLevel, MoneyKind, ReviewPoint, ReviewSlot, ReviewSpan, ReviewTopic, WorthChange } from '../../../core/api/finance-api';
import { formatDay } from '../../../core/charts/scales';
import { classInfo } from '../../wealth/wealth-classes';
import { KINDS } from '../balance/balance-sheet';
import { euros, monthOf, monthsText } from '../budget/budget-view';
import { levelOf } from '../investing/investing-view';

export const SPANS: Record<ReviewSpan, { title: string; about: string }> = {
  Month: { title: 'Jeden Monat', about: 'Halte ich meinen Plan?' }, Quarter: { title: 'Jedes Vierteljahr', about: 'Stimmen Ziele, Verträge und Aufteilung noch?' }, Year: { title: 'Jedes Jahr', about: 'Hat sich mein Leben verändert?' },
};

/** Wo die Einzelheiten stehen. */
const VIEWS: Record<ReviewTopic, string> = { Saved: 'monat', Reserve: 'ueberblick', Goals: 'ziele', Raised: 'regelmaessig', Mix: 'anlegen', Income: 'ausgaben', Life: 'absichern', Level: 'anlegen' };

const share = (v: number | null): string => `${((v ?? 0) * 100).toLocaleString('de-DE', { maximumFractionDigits: 0 })} %`;

function textOf(p: ReviewPoint): string {
  const [v, t] = [p.value ?? 0, p.target ?? 0];
  switch (p.topic) {
    case 'Saved': return `Im ${monthOf(p.name!)} ${v >= 0 ? `blieben ${euros(v)} übrig` : `fehlten ${euros(-v)}`}${p.target === null ? '' : `, vorgenommen waren ${euros(t)}`}.`;
    case 'Reserve': return p.ok ? `Deine Reserve reicht ${monthsText(v)}, das ist genug.` : `Deine Reserve reicht ${monthsText(v)}, dein Ziel sind ${monthsText(t)}.`;
    case 'Goals': return p.ok ? (t === 1 ? 'Dein Ziel ist zu schaffen.' : `Alle ${t} Ziele sind zu schaffen.`) : `„${p.name}“ wird so nicht rechtzeitig fertig${t > 1 ? `; ${v} von ${t} Zielen sind im Plan` : ''}.`;
    case 'Raised': return p.ok ? 'Kein Vertrag ist teurer geworden.' : `${t === 1 ? `${p.name} ist` : `${t} Verträge sind`} teurer geworden, zusammen ${euros(v)} im Jahr${t === 1 ? '' : `; am meisten ${p.name}`}.`;
    case 'Mix': return p.ok ? 'Deine Aufteilung passt zu deiner Stufe.' : `${KINDS[p.name as MoneyKind].label}: ${share(v)} statt ${share(t)}. Neues Geld kann das ausgleichen.`;
    case 'Income': return p.ok ? 'Dein Einkommen hält mit den Preisen Schritt.' : 'Dein Einkommen wächst langsamer als die Preise.';
    case 'Life': return v > 0 ? `${v === 1 ? 'Eine wichtige Versicherung fehlt' : `${v} wichtige Versicherungen fehlen`} dir noch.` : 'Neuer Beruf, Kinder, Umzug oder Auto? Dann ändere deine Angaben.';
    case 'Level': return `Passt „${levelOf(p.name as MixLevel).label}“ noch zu dir? Wer sein Geld bald braucht, sollte vorsichtiger werden.`;
  }
}

const NAMES: Record<ReviewTopic, string> = { Saved: 'Sparen', Reserve: 'Reserve', Goals: 'Ziele', Raised: 'Verträge', Mix: 'Aufteilung', Income: 'Einkommen', Life: 'Lebenslage und Versicherungen', Level: 'Deine Stufe' };

export interface PointRow { topic: ReviewTopic; name: string; text: string; view: string; icon: string; tone: 'ok' | 'warn' | ''; word: string }
export interface WorthRow { title: string; before: number; now: number; change: number; text: string; caution: string | null; /** Breiten in Prozent; `null`, wenn einer der Werte negativ ist. */ widths: [number, number] | null }
export interface SlotRow { span: ReviewSpan; title: string; about: string; due: boolean; state: string; last: string | null; points: PointRow[] }

export const pointOf = (p: ReviewPoint): PointRow => ({
  topic: p.topic, name: NAMES[p.topic], text: textOf(p), view: VIEWS[p.topic],
  ...(p.ok === null ? { icon: 'help', tone: '' as const, word: 'Deine Frage' } : p.ok ? { icon: 'check_circle', tone: 'ok' as const, word: 'In Ordnung' } : { icon: 'visibility', tone: 'warn' as const, word: 'Ansehen' }),
});

/** Noch nie angesehen ist kein Versäumnis, deshalb steht dort kein „überfällig“. */
export const slotOf = (s: ReviewSlot): SlotRow => ({
  span: s.span, ...SPANS[s.span], due: s.due, state: s.next === null ? 'Noch nicht angesehen' : s.due ? 'Jetzt dran' : `Wieder ab ${formatDay(s.next)}`, last: s.last === null ? null : `Zuletzt am ${formatDay(s.last)}`, points: s.points.map(pointOf),
});

export function worthOf(w: WorthChange, span: ReviewSpan): WorthRow {
  const change = w.now - w.before;
  const rest = change - (w.saved ?? 0);
  const saved = w.saved === null ? '' : ` ${w.saved >= 0 ? `Selbst gespart hast du ${euros(w.saved)}` : `Ausgegeben hast du ${euros(-w.saved)} mehr als eingenommen`}, der Rest (${rest >= 0 ? '+' : ''}${euros(rest)}) kommt von Kursen und allem Übrigen.`;
  const most = Math.max(w.before, w.now);
  return {
    title: span === 'Year' ? 'In einem Jahr' : 'In drei Monaten', before: w.before, now: w.now, change, text: `Seit dem ${formatDay(w.since)}.${saved}`,
    caution: w.new.length ? `Damals noch nicht erfasst: ${w.new.map((c) => classInfo(c).label).join(', ')}. Dieser Teil ist kein echter Zuwachs.` : null,
    widths: w.before < 0 || w.now < 0 || most <= 0 ? null : [(w.before / most) * 100, (w.now / most) * 100],
  };
}
