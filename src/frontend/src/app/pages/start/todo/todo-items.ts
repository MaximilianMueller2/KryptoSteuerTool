import { Params } from '@angular/router';
import { HintsView } from '../../../core/api/finance-api';
import { Holding } from '../../../core/api/models';
import { StaleAccount } from '../../../core/freshness/stale-accounts';
import { hintText } from '../../finance/hints/hint-view';
import { TaxStep } from '../../tax-overview/tax-steps';

/** Etwas, das der Nutzer tun kann. `urgent`: verfälscht Zahlen oder kostet Geld, wenn es liegen bleibt. */
export interface TodoItem { id: string; text: string; link: string[]; query?: Params; urgent: boolean }

export interface TodoInput { year: number; steps: TaxStep[] | null; holdings: Holding[]; stale: StaleAccount[]; hints: HintsView | null }

const count = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`;

/** Alles Offene aus allen Bereichen an einer Stelle, Dringendes zuerst. */
export function todoItems({ year, steps, holdings, stale, hints }: TodoInput): TodoItem[] {
  const items: TodoItem[] = [];
  const open = new Set(holdings.filter((h) => h.open).map((h) => h.asset)).size;
  if (open) items.push({ id: 'coins', text: `Krypto: ${count(open, 'Coin', 'Coins')} unvollständig`, link: ['/meldung/neu'], urgent: true });
  const failed = stale.filter((s) => s.reason === 'failed').length;
  if (failed) items.push({ id: 'failed', text: `${count(failed, 'Konto', 'Konten')}: Abruf gestört`, link: ['/konten'], urgent: true });
  if (stale.length > failed) items.push({ id: 'stale', text: `${count(stale.length - failed, 'Konto', 'Konten')} vielleicht nicht aktuell`, link: ['/konten'], urgent: true });
  if (hints && !hints.bank) items.push({ id: 'bank', text: 'Kein Bankkonto verbunden', link: ['/konten'], query: { art: 'bank' }, urgent: false });
  for (const h of hints?.hints ?? []) {
    const t = hintText(h);
    items.push({ id: h.id, text: t.title, link: ['/finanzplan'], query: { ansicht: t.view }, urgent: t.urgent });
  }
  const unclear = hints?.unclear?.count ?? 0;
  if (unclear) items.push({ id: 'unclear', text: `${count(unclear, 'Ausgabe', 'Ausgaben')} noch nicht zugeordnet`, link: ['/finanzplan'], query: { ansicht: 'ungeklaert' }, urgent: false });
  const next = steps?.filter((s) => !s.done) ?? [];
  if (next.length) items.push({ id: 'tax', text: `Steuer ${year}: ${count(next.length, 'Schritt', 'Schritte')} offen`, link: next[0].link, query: next[0].query, urgent: false });
  return items.sort((a, b) => Number(b.urgent) - Number(a.urgent));
}
