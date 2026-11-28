import { DataStep } from './data-step';
import { FilingDraft } from '../filing-draft';
import { OverviewStore } from '../../api/overview-store';
import { el, flushOverview, setup, text } from '../../testing';
import { AccountStats } from '../../api/models';
import { TestBed } from '@angular/core/testing';

const tr: AccountStats = { id: 'a1', name: 'Trade Republic', platform: 'TradeRepublic', type: 'Broker', transactions: 773, years: [2024, 2025], imports: 1, lastImportAtUtc: '2026-11-28T10:00:00Z' };
const bitget: AccountStats = { id: 'b1', name: 'Bitget', platform: 'Bitget', type: 'Exchange', transactions: 0, years: [], imports: 0, lastImportAtUtc: null };

function create(accounts: AccountStats[], year = 2025) {
  const { http, create } = setup(DataStep, [FilingDraft]);
  TestBed.inject(FilingDraft).year.set(year);
  const fixture = create();
  TestBed.inject(OverviewStore).refresh();
  flushOverview(http, { accountStats: accounts, accounts: accounts.length });
  return { http, fixture };
}

describe('DataStep', () => {
  it('zeigt je Konto, ob es Daten für das Jahr hat, und bietet fehlende Plattformen an', async () => {
    const { fixture } = create([tr]);
    await fixture.whenStable();

    expect(text(fixture, 'account-Trade Republic')).toContain('Daten für 2025');
    expect(el(fixture, 'preset-TradeRepublic')).toBeNull();
    expect(el(fixture, 'preset-Bitget')).not.toBeNull();
    expect(el(fixture, 'preset-Bitvavo')).not.toBeNull();
  });

  it('legt Bitvavo als bekanntes Konto an und zeigt die Export-Hilfe', async () => {
    const { http, fixture } = create([tr]);
    await fixture.whenStable();

    (el(fixture, 'preset-Bitvavo') as HTMLButtonElement).click();
    const post = http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts');
    expect(post.request.body).toEqual({ name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL' });
    post.flush({ id: 'v1', name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL', subAccount: null });
    const bitvavo: AccountStats = { id: 'v1', name: 'Bitvavo', platform: 'Bitvavo', type: 'Exchange', transactions: 0, years: [], imports: 0, lastImportAtUtc: null };
    flushOverview(http, { accountStats: [tr, bitvavo] });
    await fixture.whenStable();

    expect(text(fixture, 'account-Bitvavo')).toContain('Transaktionsverlauf');
    expect(el(fixture, 'preset-Bitvavo')).toBeNull();
  });

  it('warnt, wenn kein Konto Daten für das Jahr hat', async () => {
    const { fixture } = create([tr, bitget], 2023);
    await fixture.whenStable();

    expect(el(fixture, 'nothing-for-year')).not.toBeNull();
    expect(text(fixture, 'account-Bitget')).toContain('Keine Daten für 2023');
  });

  it('legt bei einem Doppelklick nur ein Konto an und öffnet danach den Import', async () => {
    const { http, fixture } = create([tr]);
    await fixture.whenStable();

    const button = el(fixture, 'preset-Bitget') as HTMLButtonElement;
    button.click();
    button.click();
    const posts = http.match((r) => r.method === 'POST' && r.url === '/api/accounts');
    expect(posts.length).toBe(1);
    posts[0].flush({ id: 'b1', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC', subAccount: null });
    flushOverview(http, { accountStats: [tr, bitget] });
    await fixture.whenStable();

    expect(el(fixture, 'account-Bitget')!.querySelector('ks-import-panel')).not.toBeNull();
  });

  it('zeigt die Meldung des Servers, wenn das Konto schon existiert', async () => {
    const { http, fixture } = create([]);
    await fixture.whenStable();

    const input = el(fixture, 'other-name') as HTMLInputElement;
    input.value = 'Ledger';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    (el(fixture, 'create-other') as HTMLButtonElement).click();
    const post = http.expectOne('/api/accounts');
    expect(post.request.body).toEqual({ name: 'Ledger', type: 'Wallet', platform: 'Ledger', country: null });
    post.flush({ detail: 'Ein Konto „Ledger“ existiert bereits.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('existiert bereits');
  });

  it('bietet den Bitget-Sync nur an, wenn ein API-Key hinterlegt ist', async () => {
    const { http, fixture } = create([{ ...bitget, transactions: 5, years: [2025] }]);
    await fixture.whenStable();

    (el(fixture, 'open-import') as HTMLButtonElement).click();
    http.expectOne('/api/accounts/b1/bitget').flush({ configured: false, accountType: null, warnings: [], lastSyncAtUtc: null, lastSyncSummary: null });
    await fixture.whenStable();
    expect(el(fixture, 'sync')).toBeNull();
    expect(el(fixture, 'sync-setup')?.getAttribute('href')).toBe('/konten');
  });

  it('synchronisiert Bitget per API, wenn ein Key hinterlegt ist', async () => {
    const { http, fixture } = create([{ ...bitget, transactions: 5, years: [2025] }]);
    await fixture.whenStable();

    (el(fixture, 'open-import') as HTMLButtonElement).click();
    http.expectOne('/api/accounts/b1/bitget').flush({ configured: true, accountType: 'uta', warnings: [], lastSyncAtUtc: null, lastSyncSummary: null });
    await fixture.whenStable();
    (el(fixture, 'sync') as HTMLButtonElement).click();
    http.expectOne('/api/accounts/b1/bitget/sync').flush({
      import: { rowsRead: 3, new: 3, duplicates: 0, needsReview: 0, errors: [], unknownTypes: [], warnings: [] }, failedSections: [], warnings: [], balanceMismatches: [], balanceCheckSkipped: null,
    });
    flushOverview(http, { accountStats: [{ ...bitget, transactions: 8, years: [2025] }] });
    await fixture.whenStable();

    expect(text(fixture, 'sync-result')).toContain('3 neue Buchungen');
  });
});
