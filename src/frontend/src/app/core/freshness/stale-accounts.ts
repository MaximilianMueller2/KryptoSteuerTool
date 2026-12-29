import { AccountLedgerStatus, Connection } from '../api/models';

/** Ab so vielen Tagen ohne neuen Export gelten Daten als veraltet: Sparpläne laufen meist einmal im Monat. */
export const STALE_DAYS = 30;
/** Eine Störung beim automatischen Abruf fällt erst auf, wenn sie länger dauert. */
const FAILED_DAYS = 2;
const DAY_MS = 86_400_000;

/** `newer`: Bank oder Broker melden Bewegungen nach dem letzten Export; `old`: lange kein neuer Export; `failed`: Der automatische Abruf klappt nicht. */
export interface StaleAccount { id: string; name: string; platform: string; reason: 'newer' | 'old' | 'failed'; text: string }

/** „vor 3 Tagen“, „vor 6 Wochen“, „vor 4 Monaten“. */
export function ago(days: number): string {
  if (days < 1) return 'heute';
  if (days < 2) return 'gestern';
  if (days < 14) return `vor ${Math.floor(days)} Tagen`;
  if (days < 60) return `vor ${Math.floor(days / 7)} Wochen`;
  return days < 730 ? `vor ${Math.floor(days / 30.4)} Monaten` : `vor ${Math.floor(days / 365)} Jahren`;
}

/** Wann die Daten eines Kontos zuletzt auf dem neuesten Stand waren; `null` ohne Daten. */
export function freshAt(l: AccountLedgerStatus): string | null {
  return [l.lastUpdatedUtc, l.checkedAtUtc].filter((d): d is string => !!d).sort().at(-1) ?? null;
}

/** Verbindungen, die nur den Stand zeigen; ihre Buchungen kommen weiter aus dem Export. */
const STANDING_ONLY = ['bank', 'scalable', 'wallet'];

/** Ob der Abruf auch die Buchungen bringt; nur dann hält sich das Konto ganz von selbst aktuell. */
export const isLive = (c: Connection): boolean => !STANDING_ONLY.includes(c.provider);

/** Konten, deren Daten nicht mehr aktuell sein könnten. `newer`: Bewegungen seit dem letzten Export je Konto, wo Bank oder Broker sie melden; bei Wallets die Zahl der Coins mit anderem Bestand. */
export function staleAccounts(ledger: AccountLedgerStatus[], connections: Connection[], newer: Record<string, number>, now: number): StaleAccount[] {
  return ledger.flatMap((l): StaleAccount[] => {
    const at = freshAt(l);
    if (l.transactionCount === 0 || !at) return [];
    const days = (now - Date.parse(at)) / DAY_MS;
    const base = { id: l.accountId, name: l.account, platform: l.platform };
    const connection = connections.find((c) => c.accountId === l.accountId);
    if (connection && isLive(connection)) return connection.error && days >= FAILED_DAYS ? [{ ...base, reason: 'failed', text: `Abruf gestört, Stand ${ago(days)}` }] : [];
    const count = newer[l.accountId] ?? 0;
    // Stimmt die Blockchain mit den Buchungen überein, fehlt auch nach Monaten nichts.
    if (connection?.provider === 'wallet') return count > 0 && days >= STALE_DAYS ? [{ ...base, reason: 'old', text: `zuletzt ${ago(days)} aktualisiert` }] : [];
    if (count > 0) return [{ ...base, reason: 'newer', text: count === 1 ? '1 Bewegung seit dem letzten Export' : `${count} Bewegungen seit dem letzten Export` }];
    return days >= STALE_DAYS ? [{ ...base, reason: 'old', text: `zuletzt ${ago(days)} aktualisiert` }] : [];
  });
}
