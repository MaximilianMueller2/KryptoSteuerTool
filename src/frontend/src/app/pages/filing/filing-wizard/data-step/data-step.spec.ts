import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { DataStep } from './data-step';
import { BatchImport } from '../../../../core/upload/batch-import/batch-import';
import { FilingDraft } from '../../filing-draft';
import { OverviewStore } from '../../../../core/stores/overview-store';
import { el, flushOverview, setup, text } from '../../../../testing';
import { AccountStats } from '../../../../core/api/models';

const tr: AccountStats = { id: 'a1', name: 'Trade Republic', platform: 'TradeRepublic', type: 'Broker', transactions: 773, years: [2024, 2025], imports: 1, lastImportAtUtc: null };
const bitget: AccountStats = { id: 'b1', name: 'Bitget', platform: 'Bitget', type: 'Exchange', transactions: 5, years: [2024], imports: 1, lastImportAtUtc: null };
const status = (configured: boolean) => ({ configured, accountType: null, warnings: [], lastSyncAtUtc: null, lastSyncSummary: null, fields: [] });

function create(accountStats: AccountStats[], years: number[]) {
  const { http, create } = setup(DataStep, [FilingDraft]);
  TestBed.inject(FilingDraft).year.set(2025);
  const fixture = create();
  TestBed.inject(OverviewStore).refresh();
  flushOverview(http, { accountStats, accounts: accountStats.length, years });
  return { http, fixture };
}

describe('DataStep', () => {
  it('bietet die letzten vier Jahre und alle Jahre mit Daten an und übernimmt die Auswahl', async () => {
    const { fixture } = create([], [2019]);
    await fixture.whenStable();

    const now = new Date().getFullYear();
    const years = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.year strong')].map((s) => Number(s.textContent));
    expect(years).toEqual([2019, now - 3, now - 2, now - 1, now]);
    expect(text(fixture, 'year-2019')).toContain('Daten vorhanden');

    (el(fixture, 'year-2019') as HTMLButtonElement).click();
    expect(TestBed.inject(FilingDraft).year()).toBe(2019);
    expect(TestBed.inject(FilingDraft).effectiveLabel()).toBe('Krypto-Report 2019');
  });

  it('zeigt je Konto, ob es Daten für das Jahr hat, und hält das Hochladen zugeklappt, wenn schon Daten da sind', async () => {
    const { http, fixture } = create([tr, bitget], [2024, 2025]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(false));
    await fixture.whenStable();

    expect(text(fixture, 'account-Trade Republic')).toContain('Daten für 2025');
    expect(text(fixture, 'account-Bitget')).toContain('Nichts in 2025');
    expect(el(fixture, 'sync')).toBeNull();
    expect((el(fixture, 'upload') as HTMLDetailsElement).open).toBe(false);
  });

  it('öffnet das Hochladen, solange es für das Jahr nichts gibt', async () => {
    const { fixture } = create([], []);
    await fixture.whenStable();

    expect(el(fixture, 'no-accounts')).not.toBeNull();
    expect((el(fixture, 'upload') as HTMLDetailsElement).open).toBe(true);
    expect(el(fixture, 'batch-drop')).not.toBeNull();
  });

  it('ruft neue Bitget-Buchungen ab, wenn ein API-Key hinterlegt ist, und verschweigt fehlende Bereiche nicht', async () => {
    const { http, fixture } = create([bitget], [2024]);
    await fixture.whenStable();
    http.expectOne('/api/accounts/b1/bitget').flush(status(true));
    await fixture.whenStable();

    (el(fixture, 'sync') as HTMLButtonElement).click();
    http.expectOne('/api/accounts/b1/bitget/sync').flush({
      import: { rowsRead: 3, new: 3, duplicates: 0, needsReview: 0, errors: [], unknownTypes: [], warnings: [] }, failedSections: ['Earn'], warnings: [], balanceMismatches: [], balanceCheckSkipped: null,
    });
    flushOverview(http, { accountStats: [bitget] });
    await fixture.whenStable();

    expect(text(fixture, 'sync-result')).toContain('Bitget: 3 neue Buchungen.');
    expect(text(fixture, 'sync-result')).toContain('Nicht abrufbar: Earn');
  });

  it('hält das Hochladen offen, wenn man zum Nachreichen kommt', async () => {
    const { fixture } = create([tr], [2025]);
    await fixture.whenStable();
    const upload = el(fixture, 'upload') as HTMLDetailsElement;
    expect(upload.open).toBe(false);

    fixture.componentRef.setInput('uploading', true);
    await fixture.whenStable();
    expect(upload.open).toBe(true);
  });

  it('klappt nach dem ersten Upload nicht zu, damit die Erfolgsmeldung stehen bleibt', async () => {
    const { http, fixture } = create([], []);
    await fixture.whenStable();
    fixture.debugElement.query(By.directive(BatchImport)).componentInstance.changed.emit();
    flushOverview(http, { accountStats: [tr], accounts: 1, years: [2025] });
    await fixture.whenStable();

    expect(text(fixture, 'account-Trade Republic')).toContain('Daten für 2025');
    expect((el(fixture, 'upload') as HTMLDetailsElement).open).toBe(true);
  });
});
