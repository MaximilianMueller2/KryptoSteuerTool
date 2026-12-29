import { Hint, HintKind } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';
import { euros, monthOf } from '../budget/budget-view';
import { textOf, titleOf } from '../ideas/ideas-view';

export interface HintText { icon: string; title: string; text: string; /** Ansicht des Finanzplans mit den Einzelheiten. */ view: string; urgent: boolean }

const date = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' });
const VIEWS: Record<HintKind, string> = { Shortfall: 'leisten', Double: 'regelmaessig', Due: 'regelmaessig', Raised: 'regelmaessig', GoalLate: 'ueberblick', Idea: 'sparen' };

export function hintText(h: Hint): HintText {
  const [name, day, amount] = [h.name ?? '', h.day ? date.format(new Date(`${h.day}T00:00:00Z`)) : '', formatEur(h.amount ?? 0)];
  const say = (icon: string, title: string, text: string, urgent = false): HintText => ({ icon, title, text, view: VIEWS[h.kind], urgent });
  switch (h.kind) {
    case 'Shortfall':
      return say('trending_down', h.likely ? `Im ${monthOf(h.day!)} reicht dein Geld wahrscheinlich nicht` : `Im ${monthOf(h.day!)} könnte dein Geld knapp werden`, h.likely ? `Geht alles so weiter, fehlen am Monatsende etwa ${euros(h.amount ?? 0)}.` : 'Läuft es ungünstig, fällt dein Guthaben unter null.', true);
    case 'Double': return say('content_copy', `Vielleicht doppelt bezahlt: ${name}`, `Zweimal ${amount} kurz nacheinander, zuletzt am ${day}.`, true);
    case 'Due': return say('event', `${name} wird bald abgebucht`, `Um den ${day}, etwa ${amount}.`);
    case 'Raised': return say('trending_up', `${name} ist teurer geworden`, `Seit dem ${day}, das sind ${amount} mehr im Jahr.`);
    case 'GoalLate': return say('flag', `„${name}“ wird bis ${monthOf(h.day!)} nicht fertig`, `Dafür müsstest du ${euros(h.amount ?? 0)} im Monat zurücklegen, so viel ist nicht frei.`);
    case 'Idea': {
      const t = textOf(h.idea!);
      return say(t.icon, titleOf(h.idea!), `${t.value} ${t.unit}.${t.caution ? ' Vorläufig, es sind noch Punkte offen.' : ''}`);
    }
  }
}
