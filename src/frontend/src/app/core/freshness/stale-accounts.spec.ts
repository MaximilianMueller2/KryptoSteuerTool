import { AccountLedgerStatus, Connection } from '../api/models';
import { ago, staleAccounts } from './stale-accounts';

const now = Date.parse('2026-12-28T10:00:00Z');
const before = (days: number) => new Date(now - days * 86_400_000).toISOString();
const status = (accountId: string, days: number, over: Partial<AccountLedgerStatus> = {}) => ({ accountId, account: accountId, platform: accountId, transactionCount: 5, lastUpdatedUtc: before(days), ...over }) as AccountLedgerStatus;
const connection = (accountId: string, over: Partial<Connection> = {}): Connection => ({ accountId, account: accountId, provider: 'bitget', bookings: true, live: true, providerName: 'Bitget', running: false, lastSyncAtUtc: null, error: null, newTransactions: null, ...over });
const found = (ledger: AccountLedgerStatus[], connections: Connection[] = [], newer = {}) => staleAccounts(ledger, connections, newer, now).map((s) => [s.id, s.reason, s.text]);

describe('Veraltete Konten', () => {
  it('meldet Konten ohne Anbindung nach 30 Tagen, leere und frische nicht', () => {
    expect(found([status('a', 29), status('b', 47), status('c', 400, { transactionCount: 0, lastUpdatedUtc: null })])).toEqual([['b', 'old', 'zuletzt vor 6 Wochen aktualisiert']]);
  });

  it('zählt einen Export ohne Neues und die eigene Bestätigung als aktuell', () => {
    expect(found([status('a', 90, { checkedAtUtc: before(3) })])).toEqual([]);
  });

  it('verlässt sich bei angebundenen Börsen auf den Abruf, solange er klappt', () => {
    expect(found([status('a', 90)], [connection('a')])).toEqual([]);
    expect(found([status('a', 5)], [connection('a', { error: 'Key abgelaufen' })])).toEqual([['a', 'failed', 'Abruf gestört, Stand vor 5 Tagen']]);
    expect(found([status('a', 1)], [connection('a', { error: 'kurz weg' })])).toEqual([]);
  });

  it('meldet Bewegungen, die eine Bank nach dem letzten Export sieht, sofort', () => {
    expect(found([status('tr', 2)], [connection('tr', { provider: 'bank', bookings: false, live: false })], { tr: 3 })).toEqual([['tr', 'newer', '3 Bewegungen seit dem letzten Export']]);
    expect(found([status('tr', 40)], [connection('tr', { provider: 'bank', bookings: false, live: false })])).toEqual([['tr', 'old', 'zuletzt vor 5 Wochen aktualisiert']]);
  });

  it('mahnt bei einer Wallet nur, wenn die Blockchain etwas anderes sagt als die Buchungen', () => {
    const wallet = [connection('w', { provider: 'wallet', bookings: false, live: false })];
    expect(found([status('w', 200)], wallet)).toEqual([]);
    expect(found([status('w', 200)], wallet, { w: 1 })).toEqual([['w', 'old', 'zuletzt vor 6 Monaten aktualisiert']]);
    expect(found([status('w', 3)], wallet, { w: 1 })).toEqual([]);
  });

  it('nennt das Alter in passenden Einheiten', () => {
    expect([0.2, 1.5, 3, 20, 90, 800].map(ago)).toEqual(['heute', 'gestern', 'vor 3 Tagen', 'vor 2 Wochen', 'vor 2 Monaten', 'vor 2 Jahren']);
  });
});
