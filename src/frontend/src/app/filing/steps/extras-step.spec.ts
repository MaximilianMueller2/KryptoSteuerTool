import { TestBed } from '@angular/core/testing';
import { ExtrasStep } from './extras-step';
import { FilingDraft } from '../filing-draft';
import { OverviewStore } from '../../api/overview-store';
import { el, emptyOverview, flushOverview, setup, text } from '../../testing';
import { AccountStats } from '../../api/models';

const bitget: AccountStats = {
  id: 'b1', name: 'Bitget', platform: 'Bitget', type: 'Exchange', transactions: 10, years: [2025], imports: 1, lastImportAtUtc: null, identifier: null,
};
const tr: AccountStats = {
  id: 't1', name: 'Trade Republic', platform: 'TradeRepublic', type: 'Broker', transactions: 5, years: [2025], imports: 1, lastImportAtUtc: null, identifier: 'Depot 123',
};

describe('ExtrasStep', () => {
  it('pflegt die Kennung je Konto fürs Kontenverzeichnis und speichert sie', async () => {
    const { http, create } = setup(ExtrasStep, [FilingDraft]);
    TestBed.inject(FilingDraft).year.set(2025);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, accountStats: [bitget, tr] });
    const fixture = create();
    await fixture.whenStable();

    expect((el(fixture, 'identifier-Trade Republic') as HTMLInputElement).value).toBe('Depot 123');
    expect(text(fixture, 'identifier-missing')).toContain('1');

    const input = el(fixture, 'identifier-Bitget') as HTMLInputElement;
    input.value = 'UID 4711';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    const patch = http.expectOne((r) => r.method === 'PATCH' && r.url === '/api/accounts/b1');
    expect(patch.request.body).toEqual({ identifier: 'UID 4711' });
    patch.flush({ ...bitget, identifier: 'UID 4711', country: 'SC', subAccount: null });
    flushOverview(http, { accountStats: [{ ...bitget, identifier: 'UID 4711' }, tr] });
    await fixture.whenStable();

    expect(el(fixture, 'identifier-saved-Bitget')).not.toBeNull();
    expect(el(fixture, 'identifier-missing')).toBeNull();
  });

  it('speichert nicht, wenn sich die Kennung nicht geändert hat', async () => {
    const { http, create } = setup(ExtrasStep, [FilingDraft]);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, accountStats: [tr] });
    const fixture = create();
    await fixture.whenStable();

    (el(fixture, 'identifier-Trade Republic') as HTMLInputElement).dispatchEvent(new Event('blur'));
    http.expectNone((r) => r.method === 'PATCH');
  });
});
