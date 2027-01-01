import { Cover, CoverKind } from '../../../core/api/finance-api';
import { euros, monthOf } from '../budget/budget-view';

/** Für alle gleich, das Verbreitetste zuerst; eine Einschätzung, wer was braucht, gibt die App nicht (§ 34d GewO). */
export const COVERS: Record<CoverKind, string> = {
  Liability: 'Privathaftpflicht', Disability: 'Berufsunfähigkeit', TermLife: 'Risikoleben', Health: 'Krankenversicherung', Building: 'Wohngebäude', Car: 'Kfz-Haftpflicht', Household: 'Hausrat',
};

const WHY: Record<CoverKind, string> = {
  Liability: 'Zahlt, wenn man anderen einen Schaden zufügt.',
  Disability: 'Zahlt eine Rente, wenn man den eigenen Beruf nicht mehr ausüben kann.',
  TermLife: 'Zahlt den Angehörigen einen festen Betrag, wenn jemand während der Laufzeit stirbt.',
  Health: 'Gesetzlich vorgeschrieben. Bei Angestellten geht der Beitrag meist schon vom Gehalt ab.',
  Building: 'Zahlt für das Haus nach Feuer, Sturm oder Rohrbruch.',
  Car: 'Gesetzlich vorgeschrieben für jedes zugelassene Fahrzeug.',
  Household: 'Ersetzt die Einrichtung nach Feuer, Einbruch oder Leitungswasser.',
};

export interface CoverRow { cover: Cover; name: string; why: string; note: string | null; icon: string; tone: 'ok' | '' }

export function coverRow(c: Cover): CoverRow {
  const paid = c.seen ? `${euros(c.perYear!)} in zwölf Monaten, zuletzt ${monthOf(c.seen)}` : null;
  const [icon, tone] = c.state === 'Has' ? (['check_circle', 'ok'] as const) : c.state === 'Missing' ? (['remove_circle_outline', ''] as const) : (['help', ''] as const);
  return { cover: c, name: COVERS[c.kind], why: WHY[c.kind], icon, tone, note: c.state === 'Has' ? (paid ? `In deinen Umsätzen gefunden: ${paid}` : 'Von dir angegeben') : c.state === 'Missing' ? 'Hast du nach deiner Angabe nicht' : null };
}
