import { TestBed } from '@angular/core/testing';
import { WalletStatus } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { el, setup, text } from '../../../../testing';
import { AccountsPage } from '../../accounts-page';

const BTC = 'bc1qcr8te4kr609gcawutmrza0j4xv80jy8z306fyu';
const ETH = '0xd8dA6BF26964aF9D7eEd9e03E53415D37aA96045';
const wallet = { id: 'w1', name: 'Ledger', type: 'Wallet', platform: 'Ledger', country: null, subAccount: null, identifier: BTC };
const entry = { network: 'Bitcoin' as const, address: BTC, isKey: false, balances: { BTC: 0.5 }, unknown: 0, warning: null };
const status = (o: Partial<WalletStatus> = {}): WalletStatus => ({ configured: true, addresses: [entry], lastSyncAtUtc: '2026-12-29T10:00:00Z', standingAtUtc: '2026-12-29T10:00:00Z', error: null, differences: [], ...o });
const linked = { running: false, accounts: [{ accountId: 'w1', account: 'Ledger', provider: 'wallet', bookings: false, live: false, providerName: 'Blockchain', running: false, lastSyncAtUtc: '2026-12-29T10:00:00Z', error: null, newTransactions: 0 }] };
const URL = '/api/accounts/w1/wallet';

async function page(current?: WalletStatus) {
  const { http, create } = setup(AccountsPage);
  if (current) {
    TestBed.inject(ConnectionStore).reload();
    http.expectOne('/api/connections').flush(linked);
  }
  const fixture = create();
  http.expectOne('/api/accounts').flush([wallet]);
  await fixture.whenStable();
  if (current) http.match(URL).forEach((r) => r.flush(current));
  await fixture.whenStable();
  const type = async (value: string) => {
    const input = el(fixture, 'wallet-input') as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  return { http, fixture, type, click };
}

describe('WalletConnection', () => {
  it('schlägt die Adresse des Kontos vor und holt ihren Stand', async () => {
    const { http, fixture, click } = await page();
    http.expectNone(URL);
    await click('connection-badge');
    expect(text(fixture, 'wallet-safe')).toContain('niemals eine Seed-Phrase');
    expect((el(fixture, 'wallet-input') as HTMLInputElement).value).toBe(BTC);
    await click('wallet-save');
    const put = http.expectOne((r) => r.method === 'PUT' && r.url === URL);
    expect(put.request.body).toEqual({ addresses: [BTC] });
    put.flush(status());
    http.expectOne('/api/connections').flush(linked);
    await fixture.whenStable();
    expect(text(fixture, 'wallet-address')).toContain('0,5 BTC');
    expect((el(fixture, 'wallet-connection') as HTMLDetailsElement).open).toBe(true);
    expect(el(fixture, 'wallet-differences')).toBeNull();
  });

  it('sendet eine Seed-Phrase oder einen privaten Schlüssel nie', async () => {
    const { http, fixture, type } = await page();
    for (const secret of ['abandon '.repeat(12), 'a'.repeat(64)]) {
      await type(secret);
      expect(text(fixture, 'wallet-secret')).toContain('Gib so etwas nirgends ein');
      expect((el(fixture, 'wallet-save') as HTMLButtonElement).disabled).toBe(true);
      el(fixture, 'wallet-input')!.closest('form')!.dispatchEvent(new Event('submit'));
    }
    http.expectNone((r) => r.method === 'PUT');
  });

  it('behält beim Hinzufügen die bisherigen Adressen und nennt den Grund, wenn es nicht klappt', async () => {
    const { http, fixture, type, click } = await page(status());
    await type(ETH);
    await click('wallet-save');
    const put = http.expectOne((r) => r.method === 'PUT');
    expect(put.request.body).toEqual({ addresses: [BTC, ETH] });
    put.flush({ detail: 'Diese Adresse gehört schon zu einem anderen Konto.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(text(fixture, 'wallet-problem')).toContain('anderen Konto');
    expect((el(fixture, 'wallet-input') as HTMLInputElement).value).toBe(ETH);
  });

  it('zeigt Abweichungen, unbekannte Token und kürzt nur Kontoschlüssel', async () => {
    const key = { ...entry, address: 'zpub' + '6'.repeat(107), isKey: true };
    const sol = { ...entry, network: 'Solana' as const, address: 'So1', balances: { SOL: 3 }, unknown: 2, warning: 'Gestaktes SOL fehlt.' };
    const { fixture } = await page(status({ addresses: [key, sol], differences: [{ symbol: 'BTC', exchangeBalance: 0.5, computedHolding: 0.3, difference: 0.2 }] }));
    expect(text(fixture, 'connection-badge')).toContain('Verbunden');
    expect(text(fixture, 'wallet-differences')).toContain('BTC: 0,5 in der Wallet, 0,3 laut Buchungen');
    expect(text(fixture, 'wallet-address')).toContain('zpub666666…666666');
    expect(text(fixture, 'wallet-unknown')).toContain('2 unbekannte Token');
  });
});
