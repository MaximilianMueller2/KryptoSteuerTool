import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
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

/** Öffnet das Menü einer Karte; es liegt außerhalb der Seite. */
async function menu(fixture: Parameters<typeof el>[0], account: string): Promise<(id: string) => HTMLElement | null> {
  (el(fixture, `more-${account}`) as HTMLElement).click();
  await fixture.whenStable();
  return (id) => document.querySelector<HTMLElement>(`.mat-mdc-menu-panel [data-testid="${id}"]`);
}
const inWindow = (id: string) => document.querySelector<HTMLElement>(`ks-connect-window [data-testid="${id}"]`);

const ledger = (accountId: string, account: string, overrides: Partial<AccountLedgerStatus> = {}): AccountLedgerStatus => ({
  accountId, account, platform: account, identifier: null, transactionCount: 91,
  firstTransactionUtc: '2023-01-10T09:00:00Z', lastTransactionUtc: '2026-12-20T10:00:00Z', lastUpdatedUtc: '2026-12-24T14:30:00Z',
  state: 'Complete', completeUntilUtc: '2026-12-24T14:30:00Z', basis: 'Api', gaps: [], nextSyncDeadlineUtc: '2027-03-24T14:30:00Z', hints: [],
  files: [{ importRunId: 'r1', fileName: 'bitget-lifetime.csv', source: 'bitget-csv', committedAtUtc: '2026-12-01T10:00:00Z', newTransactions: 80, fromUtc: '2023-01-10T09:00:00Z', toUtc: '2026-11-30T10:00:00Z' }],
  api: { source: 'bitget-api', syncs: 3, lastSyncAtUtc: '2026-12-24T14:30:00Z', firstFromUtc: '2026-09-25T00:00:00Z', coveredUntilUtc: '2026-12-24T14:30:00Z', historyLimitDays: 90 },
  ...overrides,
});

describe('AccountsPage', () => {
  afterEach(() => TestBed.inject(MatDialog).closeAll());

  it('sagt auf jeder Karte oben rechts, was möglich ist, und öffnet dort das Fenster', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget, { ...bitget, id: 'o1', name: 'OKX', platform: 'OKX' }]);
    await fixture.whenStable();
    const badges = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('[data-testid="connection-badge"]')];
    expect(badges.map((b) => b.textContent?.trim())).toEqual(['Verbinden', 'Verbinden', 'Datei hochladen']);
    http.expectNone('/api/accounts/b1/bitget');
    badges[1].click();
    await fixture.whenStable();
    expect(inWindow('way-api')).not.toBeNull();
  });

  it('nennt ohne Konto zuerst den ersten Schritt', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    await fixture.whenStable();
    expect(text(fixture, 'first-account')).toContain('Wo liegt dein Geld?');
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="add-account"]')).toHaveLength(1);
    expect(el(fixture, 'first-account')!.compareDocumentPosition(el(fixture, 'upload-card')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('führt über das Menü zu Datei, Angaben und Hilfe', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget]);
    await fixture.whenStable();
    const item = await menu(fixture, 'Bitget');
    expect(item('help-Bitget')!.getAttribute('href')).toBe('/konten/hilfe?anbieter=Bitget&art=Exchange');
    item('edit-Bitget')!.click();
    await fixture.whenStable();
    expect((inWindow('form-name') as HTMLInputElement).value).toBe('Bitget');
  });

  it('öffnet das Fenster über die Adresse und räumt sie beim Schließen auf', async () => {
    const { http, create } = setup(AccountsPage);
    const router = TestBed.inject(Router);
    for (const [url, id, left] of [['/?neu=ja', 'provider-search', '/'], ['/?anbieter=Kraken', 'form-name', '/'], ['/?art=bank', 'provider-search', '/'], ['/?konto=b1&verbinden=ja', 'way-api', '/?konto=b1']]) {
      await router.navigateByUrl(url);
      const fixture = create();
      http.expectOne('/api/accounts').flush([bitget]);
      await fixture.whenStable();
      expect(inWindow(id), url).not.toBeNull();
      inWindow('connect-close')!.click();
      await fixture.whenStable();
      await vi.waitFor(() => expect(router.url).toBe(left));
      expect(el(fixture, 'find-venue')!.getAttribute('href')).toBe('/konten/finden');
      fixture.destroy();
      http.match(() => true);
    }
  });

  it('zeigt fehlende Käufe und abweichende Bestände offen auf der Karte', async () => {
    const { http, create } = setup(AccountsPage);
    const wallet = { id: 'w1', name: 'Ledger', type: 'Wallet', platform: 'Ledger', country: null, subAccount: null, identifier: 'bc1' };
    const link = (accountId: string, provider: string) => ({ accountId, account: accountId, provider, bookings: false, live: false, providerName: provider, running: false, lastSyncAtUtc: '2026-12-29T10:00:00Z', error: null, newTransactions: 0 });
    TestBed.inject(ConnectionStore).reload();
    http.expectOne('/api/connections').flush({ running: false, accounts: [link('t1', 'bank'), link('w1', 'wallet')] });
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, wallet]);
    await fixture.whenStable();
    http.match('/api/accounts/t1/bank').forEach((r) => r.flush({ configured: true, newerCount: 3, newestOn: '2026-12-24' }));
    http.match('/api/accounts/w1/wallet').forEach((r) => r.flush({ configured: true, addresses: [], differences: [{ symbol: 'BTC', exchangeBalance: 0.5, computedHolding: 0.3, difference: 0.2 }] }));
    http.expectOne('/api/connections/balances').flush({
      pricesAtUtc: null, eurPrices: {},
      accounts: [{ accountId: 't1', atUtc: '2026-12-27T10:00:00Z', error: null, totalEur: 250.5, withoutPrice: [], onlyCash: true, items: [{ asset: 'EUR', amount: 250.5, eurPrice: 1, eurValue: 250.5 }] }],
    });
    await fixture.whenStable();
    expect(text(fixture, 'newer')).toMatch(/3 Bewegungen.*24\.12\.2026/);
    expect(text(fixture, 'wallet-differences')).toContain('BTC: 0,5 in der Wallet, 0,3 laut Buchungen');
    expect(text(fixture, 'balance-total')).toBe('250,50 €');
    expect(text(fixture, 'live-balance')).toContain('27.12.');
    expect(text(fixture, 'connection-badge')).toContain('Verbunden');
  });

  it('zeigt die letzten Umsätze einer Bank erst auf Wunsch', async () => {
    const { http, create } = setup(AccountsPage);
    TestBed.inject(ConnectionStore).reload();
    http.expectOne('/api/connections').flush({ running: false, accounts: [{ accountId: 'g1', account: 'Giro', provider: 'bank', bookings: false, live: false, providerName: 'ING', running: false, lastSyncAtUtc: null, error: null, newTransactions: 0 }] });
    const fixture = create();
    http.expectOne('/api/accounts').flush([{ ...tr, id: 'g1', name: 'Giro', type: 'Bank', platform: 'ING', identifier: null }]);
    await fixture.whenStable();
    http.expectNone('/api/accounts/g1/bank/moves');
    const list = el(fixture, 'bank-moves') as HTMLDetailsElement;
    list.open = true;
    list.dispatchEvent(new Event('toggle'));
    await fixture.whenStable();
    http.expectOne('/api/accounts/g1/bank/moves').flush([{ day: '2026-12-24', amount: -12.3, currency: 'EUR', name: 'Laden', purpose: 'Einkauf', kind: null }]);
    await fixture.whenStable();
    expect(text(fixture, 'bank-moves')).toMatch(/24\.12\..*Laden.*Einkauf.*-12,30.€/);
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
    http.expectOne('/api/connections/balances').flush(balances);
    await fixture.whenStable();

    expect(text(fixture, 'balance-total')).toBe('ca. 40.100,00 €');
    expect(text(fixture, 'balance-unpriced')).toContain('NEUCOIN');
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
    await fixture.whenStable();

    connections.reload();
    http.expectOne('/api/connections').flush({ running: false, accounts: [connection('Bitvavo ist gerade nicht erreichbar.')] });
    await fixture.whenStable();

    http.expectOne('/api/accounts').flush([bitvavo]);
    expect(text(fixture, 'connection-error')).toContain('nicht erreichbar');
  });

  it('bietet Löschen nur für Konten ohne Buchungen an und lädt danach neu', async () => {
    const { http, create } = setup(AccountsPage);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, accountStats: [stats('t1', 'Trade Republic', 91), stats('b1', 'Bitget', 0)] });
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget]);
    await fixture.whenStable();
    http.expectOne('/api/ledger').flush([ledger('t1', 'Trade Republic')]);
    await fixture.whenStable();

    expect((await menu(fixture, 'Trade Republic'))('delete-Trade Republic')).toBeNull();
    document.querySelector<HTMLElement>('.cdk-overlay-backdrop')!.click();
    await fixture.whenStable();
    expect(text(fixture, 'ledger-meta')).toContain('91');

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    (await menu(fixture, 'Bitget'))('delete-Bitget')!.click();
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
    await fixture.whenStable();

    const cards = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="account"]')).map((c) => c.textContent ?? '');
    expect(cards[0]).toMatch(/Broker mit Depot.*· Deutschland/);
    expect(cards[1]).toMatch(/Kryptobörse.*· Seychellen/);
    expect(text(fixture, 'identifier-Trade Republic')).toBe('Depot 123');
    expect(el(fixture, 'missing-Trade Republic')).toBeNull();
    expect(text(fixture, 'missing-Bitget')).toBe('UID ergänzen');
    // Erklärungen stehen in der Hilfe, auf der Karte klappen höchstens Buchungen auf.
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="account"] details').length).toBe(0);
  });

  it('zeigt je Konto, bis wann der Datenbestand lückenlos ist, wann er aktualisiert wurde und bietet die CSV an', async () => {
    const { http, create } = setup(AccountsPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([bitget, tr]);
    await fixture.whenStable();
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
