import { Params } from '@angular/router';
import { FilingListItem, Overview, ProfileOverview } from '../../core/api/models';

/** Ein Schritt auf dem Weg zur Steuererklärung mit seinem Stand und dem Knopf dahin. */
export interface TaxStep {
  id: 'data' | 'crypto' | 'return';
  title: string;
  text: string;
  state: string;
  tone: 'ok' | 'warn' | 'open';
  done: boolean;
  action: string;
  link: string[];
  query?: Params;
}

const plural = (n: number, one: string, many: string) => `${n.toLocaleString('de-DE')} ${n === 1 ? one : many}`;

/** Die drei Schritte eines Steuerjahres: Konten vollständig machen, Krypto prüfen, Steuererklärung ausfüllen. */
export function taxSteps(year: number, overview: Overview, filings: FilingListItem[], profiles: ProfileOverview): TaxStep[] {
  return [dataStep(year, overview.years, overview.accounts, overview.transactions), cryptoStep(year, filings), returnStep(year, profiles)];
}

function dataStep(year: number, years: number[], accounts: number, transactions: number): TaxStep {
  const done = years.includes(year);
  return {
    id: 'data', title: 'Konten vollständig machen', text: transactions === 0 ? 'Nur nötig, wenn du Coins, Aktien oder Fonds hast. Sonst fang gleich mit Schritt 3 an.' : 'Alle Käufe und Verkäufe deiner Börsen und Broker, abgerufen oder als Datei.', done,
    tone: done ? 'ok' : 'open',
    state: transactions === 0 ? 'Noch keine Daten'
      : done ? `${plural(accounts, 'Konto', 'Konten')}, ${plural(transactions, 'Buchung', 'Buchungen')}` : `Noch keine Buchungen für ${year}`,
    action: done ? 'Konten ansehen' : 'Zu den Konten', link: ['/konten'],
  };
}

function cryptoStep(year: number, filings: FilingListItem[]): TaxStep {
  // Die Liste ist nach Speicherzeit sortiert; für den Stand des Jahres zählt der neueste Report.
  const latest = filings.filter((f) => f.year === year).sort((a, b) => b.createdAtUtc.localeCompare(a.createdAtUtc))[0];
  const base = { id: 'crypto' as const, title: 'Krypto prüfen', text: 'Die App rechnet Gewinne und Haltefristen aus und fragt nach, wenn etwas unklar ist.' };
  if (!latest) return { ...base, done: false, tone: 'open', state: 'Noch nicht geprüft', action: 'Prüfen', link: ['/meldung/neu'], query: { jahr: year } };
  if (latest.dataChanged) return { ...base, done: false, tone: 'warn', state: 'Neue Daten seit dem letzten Report', action: 'Neu berechnen', link: ['/meldung/neu'], query: { ersetzt: latest.id } };
  if (latest.isDraft) {
    return {
      ...base, done: false, tone: 'warn', state: `${plural(latest.findings, 'Punkt', 'Punkte')} noch offen`, action: 'Punkte klären',
      link: ['/meldung/neu'], query: { ersetzt: latest.id, schritt: 'pruefen' },
    };
  }
  return { ...base, done: true, tone: 'ok', state: 'Fertig, Krypto-Report gespeichert', action: 'Report ansehen', link: ['/meldung', latest.id] };
}

function returnStep(year: number, overview: ProfileOverview): TaxStep {
  const persons = overview.profiles.filter((p) => p.kind === 'Person');
  const returns = persons.flatMap((p) => p.returns.filter((r) => r.year === year));
  const base = { id: 'return' as const, title: 'Steuererklärung ausfüllen', text: 'Lohn und Ausgaben ergänzen, Erstattung sehen, Werte nach Mein ELSTER übertragen.' };
  if (returns.length === 0) {
    return persons.length === 0
      ? { ...base, done: false, tone: 'open', state: 'Noch nicht begonnen', action: 'Anfangen', link: ['/steuererklaerung'] }
      : { ...base, done: false, tone: 'open', state: 'Noch nicht begonnen', action: 'Starten', link: ['/steuererklaerung'] };
  }
  const done = returns.every((r) => r.submittedAtUtc);
  return {
    ...base, done, tone: done ? 'ok' : 'open', state: done ? 'Abgegeben' : 'In Arbeit', action: done ? 'Ansehen' : 'Weitermachen',
    link: returns.length === 1 ? ['/steuererklaerung', returns[0].id] : ['/steuererklaerung'],
  };
}
