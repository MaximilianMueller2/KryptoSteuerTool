import { OpenDebt } from '../../../core/api/finance-api';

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
