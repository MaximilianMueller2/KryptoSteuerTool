import { Cover, CoverKind, LifeFacts, OpenDebt, WorkKind } from '../../../core/api/finance-api';
import { euros, monthOf } from '../budget/budget-view';
import { COVERS } from '../checkup/checkup-view';

export const WORK: { id: WorkKind; label: string }[] = [
  { id: 'Employee', label: 'Angestellt' }, { id: 'CivilServant', label: 'Verbeamtet' }, { id: 'SelfEmployed', label: 'Selbstständig' }, { id: 'Student', label: 'Ausbildung oder Studium' }, { id: 'Retired', label: 'Rente oder Pension' }, { id: 'None', label: 'Etwas anderes' },
];
export const START: LifeFacts = { work: 'Employee', dependants: false, home: false, car: false };

const WHY: Record<CoverKind, string> = {
  Liability: 'Zahlt, wenn du anderen einen Schaden zufügst. Der kann in die Millionen gehen.',
  Disability: 'Ersetzt dein Einkommen, wenn du nicht mehr arbeiten kannst. Der gesetzliche Schutz reicht meist nicht.',
  TermLife: 'Sichert die ab, die auf dein Einkommen angewiesen sind.',
  Health: 'Ist Pflicht. Als Selbstständiger kümmerst du dich selbst darum.',
  Building: 'Zahlt nach Feuer, Sturm oder Rohrbruch. Ohne sie wäre das Haus weg, der Kredit nicht.',
  Car: 'Ist Pflicht für jedes angemeldete Fahrzeug.',
  Household: 'Ersetzt deine Einrichtung. Sinnvoll, wenn du sie nicht aus der Reserve neu kaufen könntest.',
};
const NEEDS = { Must: 'Unverzichtbar', Advised: 'Sehr wichtig', Optional: 'Kann sinnvoll sein' };

export interface CoverRow { cover: Cover; name: string; why: string; need: string; note: string | null; icon: string; tone: 'ok' | 'warn' | '' }

export function coverRow(c: Cover): CoverRow {
  const paid = c.seen ? `${euros(c.perYear!)} in zwölf Monaten, zuletzt ${monthOf(c.seen)}` : null;
  const [icon, tone] = c.state === 'Has' ? (['check_circle', 'ok'] as const) : c.state === 'Missing' && c.need !== 'Optional' ? (['error', 'warn'] as const) : (['help', ''] as const);
  return { cover: c, name: COVERS[c.kind], why: WHY[c.kind], need: NEEDS[c.need], icon, tone, note: c.state === 'Has' ? (paid ? `In deinen Umsätzen gefunden: ${paid}` : 'Von dir angegeben') : c.state === 'Missing' ? 'Fehlt laut deiner Angabe' : null };
}

export interface Payoff { months: number; interest: number }
/** Länger läuft kein Kredit. */
const MOST = 1200;

/** Alle Kredite mit ihren Raten; `extra` geht zuerst in den teuersten, danach in den nächsten. `null`, wenn eine Rate nicht einmal die Zinsen deckt. */
export function payoff(debts: OpenDebt[], extra: number): Payoff | null {
  const open = debts.filter((d) => d.remaining > 0).map((d) => ({ ...d })).sort((a, b) => b.rate - a.rate);
  let interest = 0;
  for (let month = 0; month < MOST; month++) {
    if (open.every((d) => d.remaining <= 0)) return { months: month, interest };
    let more = extra;
    for (const d of open.filter((x) => x.remaining > 0)) {
      const due = (d.remaining * d.rate) / 1200;
      interest += due;
      const paid = Math.min(d.remaining + due, d.payment + more);
      more = Math.max(0, Math.min(more, d.payment + more - paid));
      d.remaining += due - paid;
      if (d.remaining < 0.005) d.remaining = 0;
    }
  }
  return null;
}

/** „2 Jahre und 1 Monat“; mit `dative` nach „in“: „2 Jahren und 1 Monat“. */
export function spanText(months: number, dative = false): string {
  const [years, rest, n] = [Math.floor(months / 12), months % 12, dative ? 'n' : ''];
  return [years === 1 ? '1 Jahr' : years ? `${years} Jahre${n}` : null, rest === 1 ? '1 Monat' : rest || !years ? `${rest} Monate${n}` : null].filter(Boolean).join(' und ');
}
