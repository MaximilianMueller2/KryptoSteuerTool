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
});
