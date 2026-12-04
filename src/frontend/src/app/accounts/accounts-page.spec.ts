import { TestBed } from '@angular/core/testing';
import { AccountsPage } from './accounts-page';
import { OverviewStore } from '../api/overview-store';
import { AccountStats } from '../api/models';
import { el, emptyOverview, flushOverview, setup, text } from '../testing';

const bitget = { id: 'b1', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC', subAccount: null };
const tr = { id: 't1', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE', subAccount: null, identifier: 'Depot 123' };
const stats = (id: string, name: string, transactions: number): AccountStats => ({
  id, name, platform: name, type: 'Exchange', transactions, years: transactions ? [2024, 2025] : [], imports: transactions ? 1 : 0, lastImportAtUtc: null,
});

function input(fixture: Parameters<typeof el>[0], id: string, value: string): void {
  const field = el(fixture, id) as HTMLInputElement;
  field.value = value;
  field.dispatchEvent(new Event('input'));
}
const holding = { accountId: 't1', account: 'Trade Republic', asset: 'XRP', quantity: 146.728991, costEur: 70, lots: 1, oldestAcquired: '2024-11-04', nextTaxFreeFrom: '2025-11-05' };
const status = (configured: boolean) => ({ configured, accountType: configured ? 'uta' : null, warnings: configured ? ['Schreibrecht aktiv'] : [], lastSyncAtUtc: null, lastSyncSummary: null });
const syncResult = {
  import: { rowsRead: 10, new: 8, duplicates: 2, needsReview: 0, errors: [], unknownTypes: [], warnings: [] },
  failedSections: ['Earn'], warnings: ['Hinweis'],
  balanceMismatches: [{ symbol: 'USDT', exchangeBalance: 100, computedHolding: 90, difference: 10 }], balanceCheckSkipped: null,
};

describe('AccountsPage', () => {
  it('zeigt den Bestand und bietet nur für Bitget-Konten die API-Anbindung an', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget]);
    http.expectOne('/api/tax/holdings').flush([holding]);
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="account"]').length).toBe(2);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="api-key"]').length).toBe(1);
    expect(text(fixture, 'holdings')).toContain('XRP');
    expect(text(fixture, 'holdings')).toContain('146,728991');
  });

  it('speichert den Key, leert danach das Formular und zeigt Rechte-Warnungen', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    http.expectOne('/api/tax/holdings').flush([]);
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    await fixture.whenStable();

    for (const [id, value] of [['api-key', 'k'], ['secret', 's'], ['passphrase', 'p']]) {
      const input = el(fixture, id) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    await fixture.whenStable();
    (el(fixture, 'save-key') as HTMLButtonElement).click();
    const put = http.expectOne((r) => r.method === 'PUT' && r.url === '/api/accounts/b1/bitget');
    expect(put.request.body).toEqual({ apiKey: 'k', secret: 's', passphrase: 'p' });
    put.flush(status(true));
    await fixture.whenStable();

    expect(el(fixture, 'api-key')).toBeNull();
    expect(text(fixture, 'configured')).toContain('Unified Trading Account');
    expect(text(fixture, 'key-warning')).toContain('Schreibrecht');
  });

  it('synchronisiert und zeigt Ergebnis, Fehlabschnitte und Saldo-Abweichungen', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    http.expectOne('/api/tax/holdings').flush([]);
    http.expectOne('/api/accounts/b1/bitget').flush(status(true));
    await fixture.whenStable();

    (el(fixture, 'sync') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts/b1/bitget/sync').flush(syncResult);
    http.expectOne((r) => r.method === 'GET' && r.url === '/api/accounts/b1/bitget').flush(status(true));
    http.expectOne('/api/tax/holdings').flush([holding]);
    await fixture.whenStable();

    expect(text(fixture, 'sync-result')).toContain('8');
    expect(text(fixture, 'failed-sections')).toContain('Earn');
    expect(text(fixture, 'mismatches')).toContain('USDT');
    expect(text(fixture, 'holdings')).toContain('XRP');
  });

  it('zeigt Fehler des Syncs', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    http.expectOne('/api/tax/holdings').flush([]);
    http.expectOne('/api/accounts/b1/bitget').flush(status(true));
    await fixture.whenStable();

    (el(fixture, 'sync') as HTMLButtonElement).click();
    http.expectOne('/api/accounts/b1/bitget/sync').flush({ detail: 'Bitget lehnt den Key ab.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('lehnt');
  });

  it('bietet Löschen nur für Konten ohne Buchungen an und lädt danach neu', async () => {
    const { http, create } = setup(AccountsPage);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, accountStats: [stats('t1', 'Trade Republic', 91), stats('b1', 'Bitget', 0)] });
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget]);
    http.expectOne('/api/tax/holdings').flush([]);
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    await fixture.whenStable();

    expect(el(fixture, 'delete-Trade Republic')).toBeNull();
    expect(text(fixture, 'account')).toContain('91');

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    (el(fixture, 'delete-Bitget') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/accounts/b1').flush(null);
    http.expectOne('/api/accounts').flush([tr]);
    flushOverview(http, { accountStats: [stats('t1', 'Trade Republic', 91)] });
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="account"]').length).toBe(1);
    confirm.mockRestore();
  });

  it('zeigt Klartext, die Kennung und was fürs Finanzamt fehlt', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget]);
    http.expectOne('/api/tax/holdings').flush([]);
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    await fixture.whenStable();

    const cards = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="account"]')).map((c) => c.textContent ?? '');
    expect(cards[0]).toContain('Broker / Depot · Trade Republic · Deutschland');
    expect(cards[1]).toContain('Börse · Bitget · Seychellen');
    expect(text(fixture, 'identifier-Trade Republic')).toBe('Depot 123');
    expect(el(fixture, 'complete-Trade Republic')).not.toBeNull();
    expect(text(fixture, 'missing-Bitget')).toContain('Kennung');
    expect(text(fixture, 'incomplete')).toContain('1 Konto braucht');
  });

  it('legt ein Konto mit Vorlage und Kennung an', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    http.expectOne('/api/tax/holdings').flush([]);
    await fixture.whenStable();
    expect(el(fixture, 'no-accounts')).not.toBeNull();

    (el(fixture, 'add-account') as HTMLButtonElement).click();
    await fixture.whenStable();
    (el(fixture, 'provider-Bitvavo') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect((el(fixture, 'form-name') as HTMLInputElement).value).toBe('Bitvavo');
    expect(fixture.nativeElement.textContent).toContain('Kunden-ID');
    input(fixture, 'form-identifier', ' 4711 ');
    await fixture.whenStable();
    (el(fixture, 'form-save') as HTMLButtonElement).click();

    const post = http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts');
    expect(post.request.body).toEqual({ name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL', subAccount: null, identifier: '4711' });
    post.flush({ id: 'v1', name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL', subAccount: null, identifier: '4711' });
    http.expectOne('/api/accounts').flush([{ id: 'v1', name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL', subAccount: null, identifier: '4711' }]);
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'add-card')).toBeNull();
    expect(text(fixture, 'identifier-Bitvavo')).toBe('4711');
    expect(el(fixture, 'complete')).not.toBeNull();
  });

  it('legt eine Wallet mit eigenem Namen an; der Name ist Pflicht', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    http.expectOne('/api/tax/holdings').flush([]);
    await fixture.whenStable();

    (el(fixture, 'add-account') as HTMLButtonElement).click();
    await fixture.whenStable();
    (el(fixture, 'provider-Wallet') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect((el(fixture, 'form-save') as HTMLButtonElement).disabled).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('niemals Seed-Phrase');

    input(fixture, 'form-name', 'Ledger Nano');
    input(fixture, 'form-platform', 'Ledger');
    input(fixture, 'form-identifier', 'bc1qxyz');
    await fixture.whenStable();
    (el(fixture, 'form-save') as HTMLButtonElement).click();

    const post = http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts');
    expect(post.request.body).toEqual({ name: 'Ledger Nano', type: 'Wallet', platform: 'Ledger', country: null, subAccount: null, identifier: 'bc1qxyz' });
  });

  it('bearbeitet die Angaben eines Kontos und zeigt einen Namenskonflikt', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr]);
    http.expectOne('/api/tax/holdings').flush([]);
    await fixture.whenStable();

    (el(fixture, 'edit-Trade Republic') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect((el(fixture, 'form-identifier') as HTMLInputElement).value).toBe('Depot 123');
    input(fixture, 'form-name', 'Bitget');
    input(fixture, 'form-identifier', 'Depot 999');
    await fixture.whenStable();
    (el(fixture, 'form-save') as HTMLButtonElement).click();

    const patch = http.expectOne((r) => r.method === 'PATCH' && r.url === '/api/accounts/t1');
    expect(patch.request.body).toEqual({ name: 'Bitget', type: 'Broker', country: 'DE', subAccount: '', identifier: 'Depot 999' });
    patch.flush({ detail: 'Ein Konto „Bitget“ existiert bereits.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('existiert bereits');
    expect(el(fixture, 'form-save')).not.toBeNull();
  });
});
