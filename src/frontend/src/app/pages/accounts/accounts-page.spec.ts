import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { AccountsPage } from './accounts-page';
import { UploadService } from '../../core/upload/upload-service';
import { BatchImport } from '../../core/upload/batch-import/batch-import';
import { ConnectionStore } from '../../core/stores/connection-store';
import { OverviewStore } from '../../core/stores/overview-store';
import { AccountLedgerStatus, AccountStats, BatchFileResult } from '../../core/api/models';
import { el, emptyOverview, flushOverview, setup, text } from '../../testing';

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
/** Tippt in die Suche und liefert die Einträge der Liste (sie liegt außerhalb der Seite). */
async function search(fixture: Parameters<typeof el>[0], query: string): Promise<HTMLElement[]> {
  el(fixture, 'provider-search')!.dispatchEvent(new Event('focusin'));
  input(fixture, 'provider-search', query);
  await fixture.whenStable();
  return Array.from(document.querySelectorAll<HTMLElement>('mat-option'));
}
async function pick(fixture: Parameters<typeof el>[0], query: string, option: string): Promise<void> {
  (await search(fixture, query)).find((o) => o.dataset['testid'] === option)!.click();
  await fixture.whenStable();
}
async function openForm(fixture: Parameters<typeof el>[0]): Promise<void> {
  (el(fixture, 'add-account') as HTMLButtonElement).click();
  await fixture.whenStable();
}
const field = (name: string, label: string, secret = true) => ({ name, label, secret, lines: false });
const fields = [field('apiKey', 'API-Key', false), field('secret', 'Secret'), field('passphrase', 'Passphrase')];
const status = (configured: boolean) => ({ configured, accountType: configured ? 'uta' : null, warnings: configured ? ['Schreibrecht aktiv'] : [], lastSyncAtUtc: null, lastSyncSummary: null, fields });
const syncResult = {
  import: { rowsRead: 10, new: 8, duplicates: 2, needsReview: 0, errors: [], unknownTypes: [], warnings: [] },
  failedSections: ['Earn'], warnings: ['Hinweis'],
  balanceMismatches: [{ symbol: 'USDT', exchangeBalance: 100, computedHolding: 90, difference: 10 }], balanceCheckSkipped: null,
};

const ledger = (accountId: string, account: string, overrides: Partial<AccountLedgerStatus> = {}): AccountLedgerStatus => ({
  accountId, account, platform: account, identifier: null, transactionCount: 91,
  firstTransactionUtc: '2023-01-10T09:00:00Z', lastTransactionUtc: '2026-12-20T10:00:00Z', lastUpdatedUtc: '2026-12-24T14:30:00Z',
  state: 'Complete', completeUntilUtc: '2026-12-24T14:30:00Z', basis: 'Api', gaps: [], nextSyncDeadlineUtc: '2027-03-24T14:30:00Z', hints: [],
  files: [{ importRunId: 'r1', fileName: 'bitget-lifetime.csv', source: 'bitget-csv', committedAtUtc: '2026-12-01T10:00:00Z', newTransactions: 80, fromUtc: '2023-01-10T09:00:00Z', toUtc: '2026-11-30T10:00:00Z' }],
  api: { source: 'bitget-api', syncs: 3, lastSyncAtUtc: '2026-12-24T14:30:00Z', firstFromUtc: '2026-09-25T00:00:00Z', coveredUntilUtc: '2026-12-24T14:30:00Z', historyLimitDays: 90 },
  ...overrides,
});

describe('AccountsPage', () => {
  it('bietet die API-Anbindung nur an, wo es eine gibt', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="account"]').length).toBe(2);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="api-key"]').length).toBe(1);
    // Zugeklappt, bis man die Anbindung will.
    const connection = el(fixture, 'api-connection') as HTMLDetailsElement;
    expect(connection.open).toBe(false);
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="connection-badge"]')].map((b) => b.getAttribute('data-state'))).toEqual(['possible', 'possible']);
    (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('[data-state="possible"]')[1].click();
    await fixture.whenStable();
    expect(connection.open).toBe(true);
    expect(text(fixture, 'no-login')).toContain('Passwort braucht die App nie');
  });

  it('öffnet von der Startseite aus gleich die Suche und räumt die Adresse danach auf', async () => {
    const { create } = setup(AccountsPage);
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/?neu=ja');
    const fixture = create();
    await fixture.whenStable();
    expect(el(fixture, 'provider-search')).not.toBeNull();
    (el(fixture, 'form-cancel') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(el(fixture, 'add-card')).toBeNull();
    expect(router.url).toBe('/');
  });

  it('öffnet das Formular mit dem Anbieter aus dem Finder und führt sonst dorthin', async () => {
    const { http, create } = setup(AccountsPage, [{ provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap({})), snapshot: { queryParamMap: convertToParamMap({ anbieter: 'Kraken' }) } } }]);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    expect(text(fixture, 'chosen')).toContain('Kraken');
    (el(fixture, 'form-cancel') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(el(fixture, 'add-card')).toBeNull();
    expect(el(fixture, 'find-venue')!.getAttribute('href')).toBe('/konten/finden');
  });

  it('sucht nur nach Banken, wenn jemand ein Bankkonto verbinden will', async () => {
    const { http, create } = setup(AccountsPage, [{ provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap({})), snapshot: { queryParamMap: convertToParamMap({ art: 'bank' }) } } }]);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    expect(text(fixture, 'account-form')).toContain('Deine Bank suchen');
    const input = el(fixture, 'provider-search') as HTMLInputElement;
    input.dispatchEvent(new Event('focusin'));
    await fixture.whenStable();
    expect(document.querySelector('[data-testid="bank-ING"]')).not.toBeNull();
    expect(document.querySelector('[data-testid^="provider-"]:not(input)')).toBeNull();
  });

  it('speichert den Key, leert danach das Formular und zeigt Rechte-Warnungen', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    await fixture.whenStable();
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
    // Holt die Buchungen gleich mit.
    http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts/b1/bitget/sync').flush(syncResult);
    expect(text(fixture, 'configured')).toContain('Unified Trading Account');
    expect(text(fixture, 'key-warning')).toContain('Schreibrecht');
  });

  it('synchronisiert und zeigt Ergebnis, Fehlabschnitte und Saldo-Abweichungen', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(true));
    await fixture.whenStable();

    (el(fixture, 'sync') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts/b1/bitget/sync').flush(syncResult);
    http.expectOne((r) => r.method === 'GET' && r.url === '/api/accounts/b1/bitget').flush(status(true));
    await fixture.whenStable();

    expect(text(fixture, 'sync-result')).toContain('8');
    expect(text(fixture, 'failed-sections')).toContain('Earn');
    expect(text(fixture, 'mismatches')).toContain('USDT');
  });

  it('zeigt Fehler des Syncs', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(true));
    await fixture.whenStable();

    (el(fixture, 'sync') as HTMLButtonElement).click();
    http.expectOne('/api/accounts/b1/bitget/sync').flush({ detail: 'Bitget lehnt den Key ab.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('lehnt');
  });

  const balances = {
    pricesAtUtc: '2026-12-26T12:00:00Z', eurPrices: { XRP: 2, BTC: 80000 },
    accounts: [{
      accountId: 'v1', atUtc: '2026-12-26T12:00:00Z', error: null, totalEur: 40100, withoutPrice: ['NEUCOIN'],
      items: [{ asset: 'BTC', amount: 0.5, eurPrice: 80000, eurValue: 40000 }, { asset: 'EUR', amount: 100, eurPrice: 1, eurValue: 100 }, { asset: 'NEUCOIN', amount: 7, eurPrice: null, eurValue: null }],
    }],
  };
  const bitvavo = { id: 'v1', name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL', subAccount: null, identifier: '4711' };

  describe('Kategorien', () => {
    const cards = (f: Parameters<typeof el>[0]) => [...(f.nativeElement as HTMLElement).querySelectorAll<HTMLDetailsElement>('details.category')];
    const wallet = { id: 'w1', name: 'Ledger', type: 'Wallet', platform: 'Ledger', country: null, subAccount: null, identifier: 'bc1' };
    const wealth = {
      atUtc: '', totalEur: 5500, cashHints: [], problems: [], groups: [{ class: 'Cash', valueEur: 5500, withoutValue: [], positions: [
        { class: 'Cash', name: 'Tagesgeld', accountId: null, valueEur: 5000, valuedOn: null, basis: 'Manual', possessionId: 'p1', coin: null },
        { class: 'Securities', name: 'ETF', accountId: 't1', valueEur: 500, valuedOn: null, basis: 'Bookings', possessionId: null, coin: null },
      ] }],
    };
    const open = async (accounts: object[], w: object | null = null) => {
      const { http, create } = setup(AccountsPage);
      const fixture = create();
      http.expectOne('/api/accounts').flush(accounts);
      if (w) http.expectOne('/api/wealth').flush(w);
      await fixture.whenStable();
      return { http, fixture };
    };

    it('fasst Konten und Eingetragenes in zugeklappten Karten zusammen, ohne leere Kategorien', async () => {
      const { fixture } = await open([tr, wallet], wealth);
      expect(cards(fixture).map((c) => [c.dataset['testid'], c.open])).toEqual([['category-banks', false], ['category-brokers', false], ['category-wallets', false]]);
      expect(text(fixture, 'category-banks')).toContain('5.000 €');
      expect(text(fixture, 'category-banks')).toContain('Tagesgeld');
      expect(text(fixture, 'category-brokers')).toContain('500 €');
    });

    it('klappt die einzige Kategorie gleich auf', async () => {
      const { fixture } = await open([tr]);
      expect(cards(fixture).map((c) => c.open)).toEqual([true]);
    });

    it('behält Aufgeklapptes, wenn neue Daten eintreffen', async () => {
      const { http, fixture } = await open([tr, wallet]);
      cards(fixture)[1].open = true;
      cards(fixture)[1].dispatchEvent(new Event('toggle'));
      await fixture.whenStable();
      (fixture.componentInstance as unknown as { reload(): void }).reload();
      http.expectOne('/api/accounts').flush(structuredClone([tr, wallet]));
      http.match('/api/wealth').forEach((r) => !r.cancelled && r.flush(structuredClone(wealth)));
      await fixture.whenStable();
      expect(cards(fixture).map((c) => [c.dataset['testid'], c.open])).toEqual([['category-banks', false], ['category-brokers', false], ['category-wallets', true]]);
    });
  });

  it('zeigt den Kontostand der Börse mit Wert und nennt Coins ohne Kurs', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitvavo]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/v1/bitvavo').flush(status(true));
    http.expectOne('/api/connections/balances').flush(balances);
    await fixture.whenStable();

    expect(text(fixture, 'balance-total')).toBe('ca. 40.100,00 €');
    expect(text(fixture, 'balance-unpriced')).toContain('NEUCOIN');
  });

  it('zeigt für einen mehrzeiligen Schlüssel ein großes Feld mit dem Namen des Anbieters', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitvavo]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/v1/bitvavo').flush({ ...status(false), fields: [fields[0], { ...field('secret', 'Privater Schlüssel'), lines: true }] });
    await fixture.whenStable();

    expect(el(fixture, 'secret')!.tagName).toBe('TEXTAREA');
    expect(text(fixture, 'api-connection')).toContain('Privater Schlüssel');
    expect((el(fixture, 'save-key') as HTMLButtonElement).disabled).toBe(true);
  });

  it('verlangt bei Bitvavo keine Passphrase', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitvavo]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/v1/bitvavo').flush({ ...status(false), fields: fields.slice(0, 2) });
    await fixture.whenStable();

    expect(el(fixture, 'passphrase')).toBeNull();
    input(fixture, 'api-key', 'k');
    input(fixture, 'secret', 's');
    await fixture.whenStable();
    (el(fixture, 'save-key') as HTMLButtonElement).click();
    expect(http.expectOne((r) => r.method === 'PUT' && r.url === '/api/accounts/v1/bitvavo').request.body).toEqual({ apiKey: 'k', secret: 's' });
  });

  it('lädt nach dem automatischen Abruf neu und zeigt je Konto, wenn er gescheitert ist', async () => {
    const { http, create } = setup(AccountsPage);
    const connections = TestBed.inject(ConnectionStore);
    const connection = (error: string | null) => ({
      accountId: 'v1', account: 'Bitvavo', provider: 'bitvavo', bookings: true, live: true, providerName: 'Bitvavo', running: false, lastSyncAtUtc: null, error, newTransactions: null,
    });
    connections.reload();
    http.expectOne('/api/connections').flush({ running: true, accounts: [connection(null)] });
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitvavo]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/v1/bitvavo').flush(status(true));
    await fixture.whenStable();

    connections.reload();
    http.expectOne('/api/connections').flush({ running: false, accounts: [connection('Bitvavo ist gerade nicht erreichbar.')] });
    await fixture.whenStable();

    http.expectOne('/api/accounts').flush([bitvavo]);
    expect(text(fixture, 'connection-error')).toContain('nicht erreichbar');
  });

  it('nimmt bei Scalable die Depotnummer und erklärt, dass Exporte nötig sind', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([{ id: 's1', name: 'Scalable', type: 'Broker', platform: 'Scalable Capital', country: 'DE', subAccount: null }]);
    await fixture.whenStable();

    expect(text(fixture, 'missing-Scalable')).toBe('Depotnummer ergänzen');
    expect(text(fixture, 'manual-hint')).toContain('Export');
    await openForm(fixture);
    await pick(fixture, 'ing', 'provider-ING');
    expect((el(fixture, 'add-card') as HTMLElement).textContent).toContain('Depotnummer');
    expect((el(fixture, 'add-card') as HTMLElement).textContent).not.toContain('Kunden-ID');
  });

  it('bietet Löschen nur für Konten ohne Buchungen an und lädt danach neu', async () => {
    const { http, create } = setup(AccountsPage);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, accountStats: [stats('t1', 'Trade Republic', 91), stats('b1', 'Bitget', 0)] });
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    http.expectOne('/api/ledger').flush([ledger('t1', 'Trade Republic')]);
    await fixture.whenStable();

    expect(el(fixture, 'delete-Trade Republic')).toBeNull();
    expect(text(fixture, 'ledger-meta')).toContain('91');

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
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    await fixture.whenStable();

    const cards = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="account"]')).map((c) => c.textContent ?? '');
    expect(cards[0]).toContain('Broker / Depot · Deutschland');
    expect(cards[1]).toContain('Börse · Seychellen');
    expect(text(fixture, 'identifier-Trade Republic')).toBe('Depot 123');
    expect(el(fixture, 'missing-Trade Republic')).toBeNull();
    expect(text(fixture, 'missing-Bitget')).toBe('UID ergänzen');
  });

  it('legt ein Konto mit Vorlage und Kennung an', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    expect(el(fixture, 'upload-card')).not.toBeNull();

    await openForm(fixture);
    await pick(fixture, 'bitv', 'provider-Bitvavo');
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
    expect(el(fixture, 'missing-Bitvavo')).toBeNull();
  });

  it('sucht den Anbieter mit Logo, ermittelt Art und Land und zeigt sofort die Anleitung', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    await openForm(fixture);
    expect(el(fixture, 'form-save')).toBeNull();

    const options = await search(fixture, 'byb');
    expect(options.map((o) => o.dataset['testid'])).toEqual(['provider-Bybit', 'provider-custom']);
    expect(options[0].querySelector('img')?.getAttribute('src')).toBe('logos/bybit.svg');

    await pick(fixture, 'ByBit', 'provider-Bybit');
    expect(text(fixture, 'chosen-type')).toBe('Börse · Österreich');
    expect((el(fixture, 'form-name') as HTMLInputElement).value).toBe('Bybit');
    expect(text(fixture, 'guide-note')).toContain('getrennte Plattformen');
    expect(text(fixture, 'guide-file')).toContain('Transaction Log');
    expect(el(fixture, 'guide-help')?.getAttribute('href')).toContain('https://www.bybit.com/');
    // Abruf und Datei gehen direkt.
    expect(text(fixture, 'guide-api')).toContain('Read-Only');
    expect(el(fixture, 'guide-direct')).not.toBeNull();
    expect(el(fixture, 'template')).toBeNull();
    expect(el(fixture, 'guide-no-api')).toBeNull();

    (el(fixture, 'change-provider') as HTMLButtonElement).click();
    await fixture.whenStable();
    // Ehrlich: Einen Key von OKX kann die App nicht verwenden.
    await pick(fixture, 'okx', 'provider-OKX');
    expect(text(fixture, 'guide-no-api')).toContain('noch nicht nutzen');
    expect(el(fixture, 'guide-api')).toBeNull();
    expect(el(fixture, 'template')?.getAttribute('href')).toBe('vorlagen/buchungen.csv');

    (el(fixture, 'change-provider') as HTMLButtonElement).click();
    await fixture.whenStable();
    await pick(fixture, 'bitget', 'provider-Bitget');
    expect(text(fixture, 'guide-api')).toContain('nur Leserechte');
    expect(el(fixture, 'guide-direct')).not.toBeNull();
    expect(el(fixture, 'template')).toBeNull();
  });

  it('nimmt mit der Eingabetaste den genauen Namen und rät sonst nichts', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    await openForm(fixture);
    const enter = async () => {
      el(fixture, 'provider-search')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
      await fixture.whenStable();
    };

    await search(fixture, 'bit');
    await enter();
    expect(el(fixture, 'chosen')).toBeNull();
    // Kraken oder Kraken Futures? Erst der ganze Name ist eindeutig.
    await search(fixture, 'krak');
    await enter();
    expect(el(fixture, 'chosen')).toBeNull();
    await search(fixture, 'kraken');
    await enter();
    expect(text(fixture, 'chosen')).toContain('Kraken');
    expect(text(fixture, 'chosen')).not.toContain('Futures');
  });

  it('nimmt mit der Eingabetaste den einzigen Treffer auch beim halben Namen', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    await openForm(fixture);
    await search(fixture, 'coinb');
    el(fixture, 'provider-search')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
    await fixture.whenStable();
    expect(text(fixture, 'chosen-type')).toBe('Börse · Luxemburg');
  });

  it('fragt bei unbekannten Anbietern nach der Art und erklärt den Unterschied', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    await openForm(fixture);

    await pick(fixture, 'Meine Paperwallet', 'provider-custom');
    expect(el(fixture, 'form-save')).toBeNull();
    expect(text(fixture, 'kind-Exchange')).toContain('kaufst und tauschst du Kryptowerte direkt');
    expect(text(fixture, 'kind-Broker')).toContain('Aktien und ETFs');
    (el(fixture, 'kind-Wallet') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('niemals Seed-Phrase');

    input(fixture, 'form-name', '');
    await fixture.whenStable();
    expect((el(fixture, 'form-save') as HTMLButtonElement).disabled).toBe(true);
    input(fixture, 'form-name', 'Tresor');
    input(fixture, 'form-identifier', 'bc1qxyz');
    await fixture.whenStable();
    (el(fixture, 'form-save') as HTMLButtonElement).click();

    const post = http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts');
    expect(post.request.body).toEqual({ name: 'Tresor', type: 'Wallet', platform: 'Meine Paperwallet', country: null, subAccount: null, identifier: 'bc1qxyz' });
  });

  it('öffnet beim leeren Konto die Anleitung und erkennt den Anbieter trotz anderer Schreibweise', async () => {
    const { http, create } = setup(AccountsPage);
    TestBed.inject(OverviewStore).refresh();
    const fixture = create();
    http.expectOne('/api/accounts').flush([{ ...bitget, id: 'y1', name: 'ByBit', platform: 'ByBit', country: null }, tr]);
    flushOverview(http, { accountStats: [stats('y1', 'ByBit', 0), stats('t1', 'Trade Republic', 91)] });
    await fixture.whenStable();

    const guides = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLDetailsElement>('[data-testid="card-guide"]'));
    // Broker stehen vor den Börsen.
    expect(guides.map((g) => g.open)).toEqual([false, true]);
    expect(guides[1].textContent).toContain('Transaction Log');
    expect(text(fixture, 'missing-ByBit')).toBe('UID und Land ergänzen');
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-account="ByBit"] img')?.getAttribute('src')).toBe('logos/bybit.svg');
  });

  it('bearbeitet die Angaben eines Kontos und zeigt einen Namenskonflikt', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr]);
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

  it('zeigt je Konto, bis wann der Datenbestand lückenlos ist, wann er aktualisiert wurde und bietet die CSV an', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget, tr]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(true));
    http.expectOne('/api/ledger').flush([
      ledger('b1', 'Bitget'),
      ledger('t1', 'Trade Republic', {
        state: 'Gap', completeUntilUtc: '2026-04-01T10:00:00Z', basis: 'File', api: null,
        gaps: [{ fromUtc: '2026-04-01T10:00:00Z', toUtc: '2026-09-01T10:00:00Z' }], hints: ['Vom 01.04.2026 bis 01.09.2026 fehlen möglicherweise Transaktionen.'],
      }),
    ]);
    await fixture.whenStable();

    const cards = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="ledger"]')).reverse() as HTMLElement[];
    expect(cards.map((c) => c.dataset['state'])).toEqual(['Complete', 'Gap']);
    expect(cards[0].textContent).toContain('Jede Transaktion bis zum');
    expect(cards[0].textContent).toContain('24.12.2026');
    expect(cards[0].querySelector('[data-testid="ledger-updated"]')?.textContent).toContain('Zuletzt aktualisiert am 24.12.2026');
    expect((cards[0].querySelector('[data-testid="ledger-download"]') as HTMLAnchorElement).getAttribute('href')).toBe('/api/ledger/b1/csv');
    expect(cards[1].textContent).toContain('Lückenlos bis zum');
    expect(cards[1].querySelector('[data-testid="ledger-hint"]')?.textContent).toContain('fehlen möglicherweise');

    (cards[0].querySelector('[data-testid="ledger-sources-toggle"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    const sources = cards[0].querySelector('[data-testid="ledger-sources"]')?.textContent ?? '';
    expect(sources).toContain('bitget-lifetime.csv');
    expect(sources).toContain('API-Abrufe');
    expect(sources).toContain('24.03.2027');
  });

  it('behauptet keine lückenlose Historie, wenn der Anfang fehlt', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr]);
    http.expectOne('/api/ledger').flush([ledger('t1', 'Bitget', { state: 'Warning', historyMissingBeforeUtc: '2024-12-25T10:00:00Z', hints: ['Vor dem 25.12.2024 fehlen Transaktionen (Spot)'] })]);
    await fixture.whenStable();

    expect(text(fixture, 'ledger-headline')).toContain('Jede Transaktion vom 25.12.2024 bis zum 24.12.2026');
    expect(text(fixture, 'ledger-hint')).toContain('fehlen Transaktionen');
  });

  it('lädt mehrere Dateien auf einmal hoch, zeigt die Zuordnung und übernimmt alle', async () => {
    const { http, create } = setup(AccountsPage);
    TestBed.inject(OverviewStore).overview.set(emptyOverview);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    http.expectOne('/api/ledger').flush([]);
    await fixture.whenStable();

    const picker = el(fixture, 'batch-files') as HTMLInputElement;
    const files = [new File(['a'], 'bitget.csv'), new File(['b'], 'export.zip')];
    Object.defineProperty(picker, 'files', { value: files });
    picker.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    // Prüft sofort, ohne zweiten Knopf.
    expect(text(fixture, 'batch-selected')).toContain('2 Dateien werden geprüft');
    const upload = http.expectOne((r) => r.method === 'POST' && r.url === '/api/imports/batch');
    const form = upload.request.body as FormData;
    expect(form.getAll('files').length).toBe(2);
    expect(form.get('accountId')).toBeNull();
    const run = (id: string, fresh: number) => ({
      id, source: 'bitget-csv', fileName: 'x', accountId: 'b1', status: 'Pending', createdAtUtc: '', committedAtUtc: null,
      report: { rowsRead: 10, new: fresh, duplicates: 2, needsReview: 0, errors: [], unknownTypes: [], warnings: [], periodFromUtc: '2023-01-10T09:00:00Z', periodToUtc: '2026-11-30T10:00:00Z' },
    });
    const results: BatchFileResult[] = [
      { fileName: 'bitget.csv', source: 'bitget-csv', accountId: 'b1', account: 'Bitget', accountCreated: true, run: run('r1', 8), skipped: null, error: null },
      { fileName: 'export.zip/notizen.txt', source: null, accountId: null, account: null, accountCreated: false, run: null, skipped: null, error: 'Dieses Dateiformat kennt die App nicht.' },
      ...['Export Earn–profit 12345678-2026-12-26 06:04:38.860.csv', 'Export Onchain history 12345678-2026-12-26 06:04:37.894.csv'].map((name) => (
        { fileName: `export.zip/${name}`, source: null, accountId: null, account: null, accountCreated: false, run: null, skipped: 'Leer: Die Datei enthält keine Buchungen.', error: null })),
    ];
    results[0].run!.report.warnings.push('Zu Beginn der Datei lagen schon 25 RENDER auf dem Konto.');
    upload.flush(results);
    // Ein neu angelegtes Konto erscheint sofort.
    http.expectOne('/api/accounts').flush([bitget]);
    http.match('/api/ledger').forEach((r) => r.flush([]));
    http.match('/api/accounts/b1/bitget').forEach((r) => r.flush(status(false)));
    flushOverview(http);
    await fixture.whenStable();

    const table = text(fixture, 'batch-results');
    expect(table).toContain('Bitget');
    expect(table).toContain('neu angelegt');
    expect(table).toContain('10.01.2023 – 30.11.2026');
    expect(table).toContain('8 neue Buchungen');
    expect(table).toContain('2 schon vorhanden');
    expect(text(fixture, 'batch-warning')).toContain('25 RENDER');
    expect(text(fixture, 'batch-problems')).toContain('notizen.txt');
    expect(text(fixture, 'batch-reason')).toContain('Dieses Dateiformat');
    // Leere Dateien stehen zusammengefasst und mit kurzem Namen, nicht als einzelne Fehlerzeilen.
    const skipped = text(fixture, 'batch-skipped');
    expect(skipped).toContain('2 weitere Dateien werden nicht gebraucht');
    expect(skipped).toContain('keine Buchungen. (2)');
    expect(skipped).toContain('Export Earn–profit.csv');
    expect(skipped).not.toContain('12345678');

    (el(fixture, 'batch-commit') as HTMLButtonElement).click();
    const commit = http.expectOne((r) => r.method === 'POST' && r.url === '/api/imports/batch/commit');
    expect(commit.request.body).toEqual({ runIds: ['r1'] });
    commit.flush({ committed: [{ ...run('r1', 8), status: 'Committed' }], unchanged: ['alt.csv'] });
    http.expectOne('/api/accounts').flush([bitget]);
    http.expectOne('/api/ledger').flush([ledger('b1', 'Bitget')]);
    // Das Feld bleibt trotz neuer Buchungen stehen, sonst wäre das Ergebnis weg.
    flushOverview(http, { transactions: 8 });
    await fixture.whenStable();

    expect(text(fixture, 'batch-done')).toContain('8 neue Buchungen übernommen');
    expect(text(fixture, 'batch-done')).toContain('1 Datei enthielt nichts Neues');
    expect(text(fixture, 'ledger-headline')).toContain('Jede Transaktion bis zum');
  });

  it('zeigt mit Daten statt des großen Felds nur den Knopf zum Hochladen', async () => {
    const { http, create } = setup(AccountsPage);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, transactions: 5 });
    const open = vi.spyOn(TestBed.inject(UploadService), 'open').mockResolvedValue();
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    await fixture.whenStable();
    expect(el(fixture, 'batch-drop')).toBeNull();
    el(fixture, 'upload')!.click();
    expect(open).toHaveBeenCalled();
  });

  it('prüft dieselben Dateien mit selbst gewähltem Dateityp neu und verwirft die alte Vorschau', async () => {
    const { http, create } = setup(BatchImport);
    const fixture = create();
    await fixture.whenStable();
    const picker = el(fixture, 'batch-files') as HTMLInputElement;
    Object.defineProperty(picker, 'files', { value: [new File(['a'], 'x.csv')] });
    picker.dispatchEvent(new Event('change'));
    const result = (id: string) => [{
      fileName: 'x.csv', source: 'bitvavo-csv', accountId: 'b1', account: 'Bitget', accountCreated: false, skipped: null, error: null,
      run: { id, source: 'bitvavo-csv', fileName: 'x.csv', accountId: 'b1', status: 'Pending', createdAtUtc: '', committedAtUtc: null, report: { rowsRead: 1, new: 1, duplicates: 0, needsReview: 0, errors: [], unknownTypes: [], warnings: [] } },
    }];
    http.expectOne('/api/imports/batch').flush(result('r1'));
    await fixture.whenStable();
    expect((el(fixture, 'batch-options') as HTMLDetailsElement).open).toBe(false);

    const zone = el(fixture, 'batch-timezone') as HTMLInputElement;
    zone.value = 'UTC+2';
    zone.dispatchEvent(new Event('change'));
    (el(fixture, 'batch-again') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/imports/r1').flush(null);
    const second = http.expectOne('/api/imports/batch').request.body as FormData;
    expect(second.get('timeZone')).toBe('UTC+2');
    expect(second.getAll('files').length).toBe(1);
  });
});
