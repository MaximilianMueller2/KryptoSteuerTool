import { Hint, HintKind } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';
import { ENTRY_PARAM } from '../../../core/navigation/sub-page';
import { euros, monthOf } from '../budget/budget-view';
import { textOf, titleOf } from '../ideas/ideas-view';

export interface HintText { icon: string; title: string; text: string; /** Ansicht des Finanzplans mit den Einzelheiten. */ view: string; /** Eintrag darin, um den es geht. */ entry: string | null; urgent: boolean }

const date = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' });
const VIEWS: Record<HintKind, string> = { Shortfall: 'leisten', Double: 'regelmaessig', Due: 'regelmaessig', Raised: 'regelmaessig', GoalLate: 'ziele', Idea: 'sparen', IncomeLow: 'ausgaben', Slipping: 'ausgaben', ReviewDue: 'kontrolle' };

function entryOf(h: Hint): string | null {
  switch (h.kind) {
    // Abgebucht wird ein Vertrag; der Termin gehört nicht zu seiner Kennung.
    case 'Due': return h.id.replace(/^due:(.*):\d{4}-\d\d-\d\d$/, 'regular:$1');
    case 'GoalLate': return h.id.replace(/^(goal:.*):\d{4}-\d\d-\d\d$/, '$1');
    case 'Double': case 'Raised': case 'Idea': return h.id;
    case 'IncomeLow': case 'Slipping': return h.day?.slice(0, 7) ?? null;
    case 'Shortfall': case 'ReviewDue': return null;
  }
}
/** Adresse, die genau zu diesem Hinweis führt. */
export const queryFor = (t: Pick<HintText, 'view' | 'entry'>): Record<string, string> => ({ ansicht: t.view, ...(t.entry ? { [ENTRY_PARAM]: t.entry } : {}) });

export function hintText(h: Hint): HintText {
  const [name, day, amount] = [h.name ?? '', h.day ? date.format(new Date(`${h.day}T00:00:00Z`)) : '', formatEur(h.amount ?? 0)];
  const say = (icon: string, title: string, text: string, urgent = false): HintText => ({ icon, title, text, view: VIEWS[h.kind], entry: entryOf(h), urgent });
  switch (h.kind) {
    case 'Shortfall':
      return say('trending_down', h.likely ? `Im ${monthOf(h.day!)} reicht dein Geld wahrscheinlich nicht` : `Im ${monthOf(h.day!)} könnte dein Geld knapp werden`, h.likely ? `Geht alles so weiter, fehlen am Monatsende etwa ${euros(h.amount ?? 0)}.` : 'Läuft es ungünstig, fällt dein Guthaben unter null.', true);
    case 'Double': return say('content_copy', `Vielleicht doppelt bezahlt: ${name}`, `Zweimal ${amount} kurz nacheinander, zuletzt am ${day}.`, true);
    case 'Due': return say('event', `${name} wird bald abgebucht`, `Um den ${day}, etwa ${amount}.`);
    case 'Raised': return say('trending_up', `${name} ist teurer geworden`, `Seit dem ${day}, das sind ${amount} mehr im Jahr.`);
    case 'GoalLate': return say('flag', `„${name}“ wird bis ${monthOf(h.day!)} nicht fertig`, `Dafür müsstest du ${euros(h.amount ?? 0)} im Monat zurücklegen, so viel ist nicht frei.`);
    case 'IncomeLow': return say('south_east', `Im ${monthOf(h.day!)} kam deutlich weniger herein`, `${euros(h.amount ?? 0)} weniger als sonst. Bleibt das so, lohnt ein Blick auf die festen Kosten.`);
    case 'Slipping': return say('trending_down', 'Zwei Monate unter deinem Sparziel', `Im Schnitt fehlten ${euros(h.amount ?? 0)} im Monat. Passt das Ziel noch, oder ist es zu streng?`);
    case 'ReviewDue': return say('event_available', 'Zeit für deinen kurzen Blick auf die Finanzen', 'Fünf Minuten genügen. Das meiste hat die App schon nachgesehen.');
    case 'Idea': {
      const t = textOf(h.idea!);
      return say(t.icon, titleOf(h.idea!), t.unit.startsWith('kostet es ') ? `Kostet ${t.value} ${t.unit.slice(10)}.` : `${t.value} ${t.unit}.`);
    }
  }
}
