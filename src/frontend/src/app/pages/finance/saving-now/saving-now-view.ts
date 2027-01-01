import { AccountStats } from '../../../core/api/models';
import { BudgetView, SavingTransfer, SavingView, StandingSaving } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';
import { RHYTHMS } from '../regular/regular-view';
import { SplitPart } from '../split-bar/split-bar';

/** Unter 0,4 % vom Einkommen ist es Rundung, kein Spielraum: 10 € bei 2.500 €. */
const least = (income: number): number => Math.max(1, income * 0.004);

export interface Whereabouts { id: string; name: string; since: string; /** Was dort aus dem Geld wurde. */ parts: SplitPart[]; paidIn: number; until: string | null; /** Warum es nichts zu zeigen gibt. */ missing: string | null; more: string | null; /** Aus diesen Überweisungen ist der Betrag ermittelt. */ transfers: SavingTransfer[] }
export interface SavingLine { id: string; label: string; value: number }
export interface SavingNowView {
  /** Regelmäßig überwiesen, auf den Monat gerechnet; 0, wenn es keine Regel gibt. */ fixed: number; /** „fest im Monat“. */ unit: string; /** Wie oft, seit wann und wohin. */ about: string;
  /** Vom Festen zu dem, was bleibt; leer, wenn beides dasselbe ist. */ lines: SavingLine[]; /** Im Schnitt wirklich zurückgelegt. */ kept: number;
  /** Bleibt nach allen üblichen Kosten noch übrig. */ more: number; /** So viel mehr wird zurückgelegt, als übrig bleibt. */ over: number; places: Whereabouts[];
}

/** Was im Schnitt wirklich zurückgelegt wird: laut festen Überweisungen, sonst laut Haushalt. */
export const keptOf = (plan: BudgetView, saving: SavingView | null): number => (saving?.standing?.length ? saving.standing.reduce((n, s) => n + s.kept, 0) : plan.saving);

/** Was heute schon zurückgelegt wird und was nach den üblichen Kosten noch ginge. `null`, solange Einkommen oder Kosten fehlen. */
export function savingNowOf(plan: BudgetView, saving: SavingView | null, accounts: AccountStats[]): SavingNowView | null {
  if (plan.free === null || plan.income === null) return null;
  const standing = saving?.standing ?? [];
  const nameOf = (s: StandingSaving) => accounts.find((a) => a.id === s.accountId)?.name ?? s.name ?? 'ein eigenes Konto';
  const LEAST = least(plan.income);
  const [kept, fixed] = [keptOf(plan, saving), standing.reduce((n, s) => n + s.perMonth, 0)];
  const [extra, returned, more] = [standing.reduce((n, s) => n + (s.extra ?? 0), 0), standing.reduce((n, s) => n + (s.returned ?? Math.max(0, s.perMonth - s.kept)), 0), plan.free - kept];
  const loose = standing.some((s) => s.pattern === 'Share' || s.pattern === 'Varying');
  const lines: SavingLine[] = [
    ...standing.map((s, i) => ({ id: `to-${i}`, label: standing.length > 1 ? `Auf „${nameOf(s)}“` : loose ? 'Überwiesen' : 'Fest überwiesen', value: s.perMonth })),
    { id: 'extra', label: 'Einzeln dazu, im Schnitt', value: extra }, { id: 'returned', label: 'Dort wieder ausgegeben oder zurückgeholt', value: -returned },
  ].filter((l) => l.id.startsWith('to-') || Math.abs(l.value) >= LEAST);
  return {
    fixed, unit: loose ? 'im Schnitt im Monat' : 'fest im Monat', about: standing.length === 1 ? `${rhythmOf(standing[0])} „${nameOf(standing[0])}“` : `auf ${standing.length} eigene Konten`,
    lines: lines.length > 1 ? lines : [], kept, more: more >= LEAST ? more : 0, over: more <= -LEAST ? -more : 0, places: standing.map((s, i) => placeOf(s, nameOf(s), i, LEAST)),
  };
}

/** Jeder spart anders: wöchentlich, vierteljährlich, als Anteil oder nach Gefühl. Der Satz nennt es, wie es ist. */
function rhythmOf(s: StandingSaving): string {
  if (s.pattern === 'Share') return `etwa ${Math.round((s.each ?? 0) * 100)} % von jedem Einkommen, auf`;
  if (s.pattern === 'Varying') return 'mal mehr, mal weniger, auf';
  if (!s.rhythm || s.rhythm === 'Monthly') return 'auf';
  const often = s.rhythm === 'Weekly' ? 'jede Woche' : s.rhythm === 'Yearly' ? 'einmal im Jahr' : s.rhythm === 'HalfYearly' ? 'jedes halbe Jahr' : RHYTHMS[s.rhythm];
  return `${often} ${euros(s.each ?? 0)} auf`;
}

function placeOf(s: StandingSaving, name: string, i: number, LEAST: number): Whereabouts {
  const base = { id: s.accountId ?? `${i}`, name, since: s.since, transfers: s.transfers ?? [] };
  if (!s.use) {
    const missing = !s.accountId ? 'Dieses Konto kennt die App noch nicht. Lege es unter „Konten“ an, dann steht hier, was aus dem Geld wurde.'
      : s.bookedUntil ? `Deine Buchungen von dort reichen nur bis ${dayOf(s.bookedUntil)}. Mit einer neueren Datei steht hier, was aus dem Geld wurde.` : null;
    return { ...base, parts: [], paidIn: 0, until: null, missing, more: null };
  }
  const u = s.use;
  return {
    ...base, paidIn: u.paidIn, until: u.until, missing: null,
    parts: [
      { id: 'invested', label: 'Angelegt', note: 'Käufe abzüglich Verkäufe', color: 'var(--ks-c3)', value: u.invested },
      { id: 'spent', label: 'Mit der Karte ausgegeben', color: 'var(--ks-c4)', value: u.spent },
      { id: 'back', label: 'Abgehoben oder weiter überwiesen', color: 'var(--ks-c5)', value: u.back },
      { id: 'left', label: 'Liegt dort als Guthaben', color: 'color-mix(in srgb, var(--ks-c3) 40%, var(--mat-sys-surface-container))', value: u.left },
    ].filter((p) => p.value >= 0.5),
    more: u.left <= -LEAST ? `Dafür kamen ${euros(-u.left)} aus Guthaben, das schon dort lag.` : u.invested <= -LEAST ? `Es wurden ${euros(-u.invested)} mehr verkauft als gekauft.` : null,
  };
}

export const dayOf = (day: string): string => `${day.slice(8, 10)}.${day.slice(5, 7)}.${day.slice(0, 4)}`;
