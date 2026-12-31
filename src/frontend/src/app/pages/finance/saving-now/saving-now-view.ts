import { AccountStats } from '../../../core/api/models';
import { BudgetView, SavingView, StandingSaving } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';
import { RHYTHMS } from '../regular/regular-view';
import { SplitPart } from '../split-bar/split-bar';

/** Unter 0,4 % vom Einkommen ist es Rundung, kein Spielraum: 10 € bei 2.500 €. */
const least = (income: number): number => Math.max(1, income * 0.004);

export interface Whereabouts { id: string; name: string; perMonth: number; since: string; /** Was dort aus dem Geld wurde. */ parts: SplitPart[]; paidIn: number; until: string | null; /** Warum es nichts zu zeigen gibt. */ missing: string | null; more: string | null }
export interface SavingNowView {
  /** Regelmäßig überwiesen, auf den Monat gerechnet; 0, wenn es keine Regel gibt. */ fixed: number; /** „gehen jeden Monat“. */ how: string; /** Wieder ausgegeben oder zurückgeholt. */ returned: number; since: string | null; to: string;
  /** Davon im Schnitt wirklich zurückgelegt. */ kept: number; /** Bleibt nach allen üblichen Kosten noch übrig. */ more: number; /** So viel mehr wird überwiesen, als übrig bleibt. */ over: number;
  parts: SplitPart[]; places: Whereabouts[];
}

/** Was heute schon zurückgelegt wird und was nach den üblichen Kosten noch ginge. `null`, solange Einkommen oder Kosten fehlen. */
export function savingNowOf(plan: BudgetView, saving: SavingView | null, accounts: AccountStats[]): SavingNowView | null {
  if (plan.free === null || plan.income === null || !plan.makeup) return null;
  const standing = saving?.standing ?? [];
  const nameOf = (s: StandingSaving) => accounts.find((a) => a.id === s.accountId)?.name ?? s.name ?? 'ein eigenes Konto';
  const kept = standing.length ? standing.reduce((n, s) => n + s.kept, 0) : plan.saving;
  const more = plan.free - kept;
  const LEAST = least(plan.income);
  const fixed = standing.reduce((n, s) => n + s.perMonth, 0);
  const m = plan.makeup;
  const seldom = [m.trips ? `etwa ${m.trips === 1 ? '1 Reise' : m.trips + ' Reisen'}` : '', m.largeCount ? `${m.largeCount === 1 ? '1 Zahlung' : m.largeCount + ' Zahlungen'} ab ${euros(m.largeFrom)}` : ''].filter(Boolean).join(' und ');
  return {
    fixed, how: standing.length === 1 ? rhythmOf(standing[0]) : 'gehen im Schnitt jeden Monat', returned: fixed - kept >= LEAST ? fixed - kept : 0, since: standing.length === 1 ? standing[0].since : null, to: standing.length === 1 ? `„${nameOf(standing[0])}“` : 'andere eigene Konten', kept,
    more: more >= LEAST ? more : 0, over: more <= -LEAST ? -more : 0,
    parts: [
      { id: 'fixed', label: 'Feste Kosten', note: 'Verträge und Abos, Jährliches auf den Monat verteilt', color: 'var(--ks-c1)', value: m.fixed },
      { id: 'everyday', label: 'Alltag', note: 'was du sonst üblicherweise ausgibst', color: 'var(--ks-c2)', value: m.everyday },
      { id: 'seldom', label: 'Urlaub und Größeres', note: seldom ? `${seldom} in ${m.months} Monaten, gleichmäßig verteilt` : '', color: 'var(--ks-c4)', value: m.travel + m.large },
      { id: 'kept', label: 'Legst du schon zurück', color: 'var(--ks-c3)', value: Math.max(0, Math.min(kept, plan.free)) },
      { id: 'more', label: 'Noch möglich', note: 'bleibt bisher auf dem Hauptkonto', color: 'color-mix(in srgb, var(--ks-c3) 40%, var(--mat-sys-surface-container))', value: Math.max(0, more) },
    ].filter((p) => p.value >= 0.5),
    places: standing.map((s, i) => placeOf(s, nameOf(s), i, LEAST)),
  };
}

/** Jeder spart anders: wöchentlich, vierteljährlich, als Anteil oder nach Gefühl. Der Satz nennt es, wie es ist. */
function rhythmOf(s: StandingSaving): string {
  if (s.pattern === 'Share') return `gehen im Schnitt jeden Monat, immer etwa ${Math.round((s.each ?? 0) * 100)} % von dem, was hereinkommt,`;
  if (s.pattern === 'Varying') return 'gehen im Schnitt jeden Monat, mal mehr, mal weniger,';
  if (!s.rhythm || s.rhythm === 'Monthly') return 'gehen jeden Monat';
  const often = s.rhythm === 'Weekly' ? 'jede Woche' : s.rhythm === 'Yearly' ? 'einmal im Jahr' : s.rhythm === 'HalfYearly' ? 'jedes halbe Jahr' : RHYTHMS[s.rhythm];
  return `im Monat: ${often.charAt(0).toUpperCase()}${often.slice(1)} gehen ${euros(s.each ?? 0)}`;
}

function placeOf(s: StandingSaving, name: string, i: number, LEAST: number): Whereabouts {
  const base = { id: s.accountId ?? `${i}`, name, perMonth: s.perMonth, since: s.since };
  if (!s.use) {
    const missing = !s.accountId ? 'Dieses Konto kennt die App noch nicht. Lege es unter „Konten“ an, dann siehst du hier, was aus dem Geld wurde.'
      : s.bookedUntil ? `Deine Buchungen von dort reichen nur bis ${dayOf(s.bookedUntil)}. Lade eine neuere Datei hoch, dann siehst du hier, was aus dem Geld wurde.` : null;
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
