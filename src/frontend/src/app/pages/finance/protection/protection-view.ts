import { Cover, CoverKind, OpenDebt } from '../../../core/api/finance-api';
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
