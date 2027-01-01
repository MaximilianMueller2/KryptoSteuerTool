import { Params } from '@angular/router';
import { formatEur } from '../../../core/charts/scales';
import { HintsView } from '../../../core/api/finance-api';
import { Holding } from '../../../core/api/models';
import { StaleAccount } from '../../../core/freshness/stale-accounts';
import { hintText, queryFor } from '../../finance/hints/hint-view';
import { gapQuery, gapText } from '../../filing/gap';
import { TaxStep } from '../../tax-overview/tax-steps';

/** Etwas, das der Nutzer tun kann. `urgent`: verfälscht Zahlen oder kostet Geld, wenn es liegen bleibt. */
export interface TodoItem { id: string; text: string; /** Grund oder Folge in einem Satz. */ why?: string; link: string[]; query?: Params; urgent: boolean }

export interface TodoInput { year: number; steps: TaxStep[] | null; holdings: Holding[]; stale: StaleAccount[]; hints: HintsView | null }

/** So viele stehen mit Namen da; der Rest zusammen, damit die Zeile kurz bleibt. */
const NAMED = 3;
/** Jeder Punkt nennt, worum es geht, und führt genau dorthin. */
function named<T>(all: T[], id: string, one: (x: T) => TodoItem, more: (n: number) => string): TodoItem[] {
  const shown = all.length > NAMED + 1 ? all.slice(0, NAMED) : all;
  const rest = all.length - shown.length;
  return [...shown.map(one), ...(rest ? [{ ...one(all[NAMED]), id, text: more(rest) }] : [])];
}

const count = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`;

/** Alles Offene aus allen Bereichen an einer Stelle, Dringendes zuerst. */
export function todoItems({ year, steps, holdings, stale, hints }: TodoInput): TodoItem[] {
  const items: TodoItem[] = [];
  const open = [...new Map(holdings.filter((h) => h.open).map((h) => [h.asset, h])).values()];
  items.push(...named(open, 'coins', (h) => ({ id: `coin-${h.asset}`, text: `${h.asset}: ${gapText(h)}`, link: ['/meldung/neu'], query: gapQuery(h), urgent: true }), (n) => `${count(n, 'weiterer Coin', 'weitere Coins')} mit offenen Punkten`));
  const failed = stale.filter((s) => s.reason === 'failed');
  items.push(...named(failed, 'failed', (s) => ({ id: `failed-${s.id}`, text: `${s.name}: Abruf gestört`, link: ['/konten'], query: { konto: s.id }, urgent: true }), (n) => `${count(n, 'weiteres Konto', 'weitere Konten')}: Abruf gestört`));
  items.push(...named(stale.filter((s) => s.reason !== 'failed'), 'stale', (s) => ({ id: `stale-${s.id}`, text: `${s.name}: ${s.text || 'vielleicht nicht aktuell'}`, link: ['/konten'], query: { konto: s.id }, urgent: true }), (n) => `${count(n, 'weiteres Konto', 'weitere Konten')} vielleicht nicht aktuell`));
  if (hints && !hints.bank) items.push({ id: 'bank', text: 'Kein Bankkonto verbunden', why: 'Ohne deine Umsätze weiß die App nicht, was dir im Monat bleibt.', link: ['/konten'], query: { art: 'bank' }, urgent: false });
  for (const h of hints?.hints ?? []) {
    const t = hintText(h);
    items.push({ id: h.id, text: t.title, why: t.text, link: ['/finanzplan'], query: queryFor(t), urgent: t.urgent });
  }
  const unclear = hints?.unclear?.count ?? 0;
  if (unclear) items.push({ id: 'unclear', text: `${count(unclear, 'Ausgabe', 'Ausgaben')} noch nicht zugeordnet`, why: `Zusammen ${formatEur(hints!.unclear!.spent)}. Bis dahin fehlen sie in den Kategorien.`, link: ['/finanzplan'], query: { ansicht: 'ungeklaert' }, urgent: false });
  const next = steps?.filter((s) => !s.done) ?? [];
  if (next.length) items.push({ id: 'tax', text: `Steuer ${year}: ${next[0].title}`, why: next[0].state || undefined, link: next[0].link, query: next[0].query, urgent: false });
  return items.sort((a, b) => Number(b.urgent) - Number(a.urgent));
}
