import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeDe from '@angular/common/locales/de';
import { FilingWizard } from './filing-wizard';
import { el, flushOverview, setup, text } from '../../../testing';

registerLocaleData(localeDe);

const summary = {
  year: 2025, lawRuleSet: 'DE-23EStG', lawVersion: '2026.1',
  section23: { proceedsEur: 3000.5, costEur: 2800.25, feesEur: 4, gainsEur: 320.75, lossesEur: 124.5, netEur: 196.25, freigrenzeEur: 1000, belowFreigrenze: true, lossCarryInEur: 0, lossUsedEur: 0, taxableEur: 0, lossCarryOutEur: 0, taxFreeAfterPeriodNetEur: 0 },
  section22: { incomeEur: 0, expensesEur: 0, netEur: 0, freigrenzeEur: 256, belowFreigrenze: true, taxableEur: 0 },
  futures: { realizedGainsEur: 0, realizedLossesEur: 0, fundingNetEur: 0, tradingFeesEur: 0, liquidationEur: 0, netEur: -1234.56, records: 1200 },
  openFindings: [],
};
const preview = (findings: number) => ({
  id: '00000000-0000-0000-0000-000000000000', year: 2025, createdAtUtc: '2026-11-28T10:00:00Z', ruleSet: 'DE-23EStG@2026.1', inputHash: 'abc', inputUnchanged: false,
  counts: { lots: 1, disposals: 7, incomes: 0, futuresRecords: 1200, transfers: 0, findings, transactions: 2500 },
  summary, findings: [], diffToPrevious: null, isDraft: findings > 0,
  byAccount: [
    { accountId: 'b1', account: 'Bitget', disposals: 0, section23NetEur: 0, incomes: 0, incomeEur: 0, futuresRecords: 1200, futuresNetEur: -1234.56 },
    { accountId: 'a1', account: 'Trade Republic', disposals: 7, section23NetEur: 196.25, incomes: 0, incomeEur: 0, futuresRecords: 0, futuresNetEur: 0 },
  ],
  nonCrypto: [{ accountId: 'a1', account: 'Trade Republic', category: 'Wertpapiere: Käufe und Verkäufe', count: 12, eurInEur: 300, eurOutEur: 1250.5 }],
});

describe('FilingWizard', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [FilingWizard],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: LOCALE_ID, useValue: 'de' }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function next(fixture: { whenStable: () => Promise<unknown> }, id: string): Promise<void> {
    (document.querySelector(`[data-testid="${id}"]`) as HTMLButtonElement).click();
    await fixture.whenStable();
  }

  function answerStepRequests(): void {
    http.match('/api/accounts').forEach((r) => r.flush([]));
    http.match('/api/tax-profiles').forEach((r) => r.flush({ profiles: [], unassignedAccounts: [], years: [] }));
    http.match((r) => r.url === '/api/review').forEach((r) => r.flush({ open: [], decisions: [], openings: [] }));
    flushOverview(http, { years: [2024, 2025], transactions: 2500 });
  }

  it('führt durch alle Schritte, zeigt die Zusammenfassung mit Aufschlüsselung und speichert den Krypto-Report', async () => {
    const fixture = TestBed.createComponent(FilingWizard);
    document.body.appendChild(fixture.nativeElement);
    flushOverview(http, { years: [2024, 2025], transactions: 2500 });
    await fixture.whenStable();

    // Der Name kommt aus dem einzigen Steuerprofil einer Person.
    http.expectOne('/api/tax-profiles').flush({
      profiles: [{ id: 'p1', kind: 'Person', displayName: 'Erika Muster', readable: true }, { id: 'p2', kind: 'Company', displayName: 'Muster GmbH', readable: true }],
      unassignedAccounts: [], years: [],
    });
    (el(fixture, 'year-2025') as HTMLButtonElement).click();
    await fixture.whenStable();

    for (const id of ['next-1', 'next-2']) {
      await next(fixture, id);
      answerStepRequests();
      await fixture.whenStable();
    }
    expect((el(fixture, 'name') as HTMLInputElement).value).toBe('Erika Muster');
    const loss = el(fixture, 'loss') as HTMLInputElement;
    loss.value = '120';
    loss.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await next(fixture, 'next-3');

    const req = http.expectOne('/api/tax/preview');
    expect(req.request.body).toEqual({ year: 2025, applyReform2027: false, lossCarryForwardInEur: 120, otherPrivateSalesGainEur: 0, section22ExpensesEur: 0 });
    req.flush(preview(0));
    await fixture.whenStable();

    expect(text(fixture, 'inputs')).toContain('Erika Muster');
    expect(text(fixture, 'inputs')).toContain('120,00');
    expect(text(fixture, 'by-account')).toContain('Bitget');
    expect(text(fixture, 'total')).toContain('-1.234,56');
    expect(text(fixture, 'non-crypto')).toContain('Wertpapiere: Käufe und Verkäufe');
    expect(text(fixture, 'non-crypto')).toContain('1.250,50');
    expect(text(fixture, 'save')).toContain('Krypto-Report speichern');

    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    (el(fixture, 'save') as HTMLButtonElement).click();
    const save = http.expectOne('/api/tax/filings');
    expect(save.request.body).toEqual({
      request: { year: 2025, applyReform2027: false, lossCarryForwardInEur: 120, otherPrivateSalesGainEur: 0, section22ExpensesEur: 0 },
      label: 'Krypto-Report 2025',
      taxpayerName: 'Erika Muster',
    });
    save.flush({ id: 'f1' });
    flushOverview(http);
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/meldung', 'f1'], { queryParams: { neu: 1 } });
    fixture.nativeElement.remove();
  });

  it('sagt im Ergebnis, wenn der Verlustvortrag nicht mehr zu den Daten passt, und rechnet auf Wunsch neu', async () => {
    const fixture = TestBed.createComponent(FilingWizard);
    document.body.appendChild(fixture.nativeElement);
    flushOverview(http, { years: [2025], transactions: 10 });
    await fixture.whenStable();
    const loss = el(fixture, 'loss') as HTMLInputElement;
    loss.value = '120';
    loss.dispatchEvent(new Event('input'));
    http.match('/api/tax/loss-carry').forEach((r) => r.flush({
      year: r.request.body.year, carryInEur: 300, firstDataYear: 2024, openFindings: 0,
      years: [{ year: 2024, carryInEur: 0, fromFiling: false, cryptoNetEur: -300, otherPrivateSalesEur: 0, totalGainEur: -300, belowFreigrenze: true, usedEur: 0, carryOutEur: 300, openFindings: 0 }],
    }));
    for (const id of ['next-1', 'next-2', 'next-3']) {
      await next(fixture, id);
      answerStepRequests();
      await fixture.whenStable();
    }
    http.expectOne('/api/tax/preview').flush(preview(0));
    await fixture.whenStable();
    expect(text(fixture, 'loss-differs')).toContain('stehen 120,00 €, aus deinen Daten ergeben sich jetzt 300,00 €');

    (el(fixture, 'loss-use') as HTMLButtonElement).click();
    const again = http.expectOne('/api/tax/preview');
    expect(again.request.body.lossCarryForwardInEur).toBe(300);
    again.flush(preview(0));
    await fixture.whenStable();
    expect(el(fixture, 'loss-differs')).toBeNull();
    fixture.nativeElement.remove();
  });

  it('speichert mit offenen Punkten als Entwurf und springt über „Punkte klären“ zurück', async () => {
    const fixture = TestBed.createComponent(FilingWizard);
    document.body.appendChild(fixture.nativeElement);
    flushOverview(http, { years: [2025], transactions: 10 });
    await fixture.whenStable();

    for (const id of ['next-1', 'next-2', 'next-3']) {
      await next(fixture, id);
      answerStepRequests();
      await fixture.whenStable();
    }
    http.expectOne('/api/tax/preview').flush(preview(13));
    await fixture.whenStable();

    expect(text(fixture, 'draft')).toContain('13 Punkte sind noch offen');
    expect(text(fixture, 'save')).toContain('Als Entwurf speichern');

    (el(fixture, 'to-review') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(http.match((r) => r.url === '/api/review').length).toBe(1);
    fixture.nativeElement.remove();
  });
});

describe('FilingWizard (Neu erstellen)', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [FilingWizard],
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: LOCALE_ID, useValue: 'de' },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({ ersetzt: 'old' }) } } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function next(fixture: { whenStable: () => Promise<unknown> }, id: string): Promise<void> {
    (document.querySelector(`[data-testid="${id}"]`) as HTMLButtonElement).click();
    await fixture.whenStable();
  }

  function answerStepRequests(): void {
    http.match('/api/accounts').forEach((r) => r.flush([]));
    http.match('/api/tax-profiles').forEach((r) => r.flush({ profiles: [], unassignedAccounts: [], years: [] }));
    http.match((r) => r.url === '/api/review').forEach((r) => r.flush({ open: [], decisions: [], openings: [] }));
    flushOverview(http, { years: [2025], transactions: 10 });
  }

  it('ersetzt beim Neu-Erstellen den alten Report erst nach erfolgreichem Speichern', async () => {
    const fixture = TestBed.createComponent(FilingWizard);
    document.body.appendChild(fixture.nativeElement);
    http.expectOne('/api/tax/filings/old').flush({
      id: 'old', year: 2025, label: 'Steuererklärung 2025', taxpayerName: 'Erika Muster', createdAtUtc: '2026-11-01T10:00:00Z',
      request: { year: 2025, lossCarryForwardInEur: 80, accountIds: ['a1'] }, ruleSet: 'x', inputHash: 'h', dataChanged: true,
      result: { summary, counts: preview(0).counts, byAccount: [], findings: 0, isDraft: false },
    });
    flushOverview(http, { years: [2025], transactions: 10 });
    await fixture.whenStable();

    for (const id of ['next-1', 'next-2', 'next-3']) {
      await next(fixture, id);
      answerStepRequests();
      await fixture.whenStable();
    }
    const req = http.expectOne('/api/tax/preview');
    expect(req.request.body.lossCarryForwardInEur).toBe(80);
    expect(req.request.body.accountIds).toEqual(['a1']);
    req.flush(preview(0));
    await fixture.whenStable();

    expect(text(fixture, 'save')).toContain('Änderungen speichern');
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    (el(fixture, 'save') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'POST' && r.url === '/api/tax/filings').flush({ id: 'new' });
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/tax/filings/old').flush(null);
    flushOverview(http);
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/meldung', 'new'], { queryParams: { neu: 1 } });
    fixture.nativeElement.remove();
  });
});

describe('FilingWizard (aus der Steuererklärung)', () => {
  it('beginnt beim Prüfen und führt zurück zur Steuererklärung', async () => {
    TestBed.configureTestingModule({
      imports: [FilingWizard],
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: LOCALE_ID, useValue: 'de' },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({ jahr: '2024', schritt: 'pruefen', zurueck: 'r1' }) } } },
      ],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(FilingWizard);
    await fixture.whenStable();

    http.expectOne((r) => r.url === '/api/review' && r.params.get('year') === '2024').flush({ open: [], decisions: [], openings: [] });
    await fixture.whenStable();
    expect(el(fixture, 'back-to-return')?.getAttribute('href')).toBe('/steuererklaerung/r1');
    expect(el(fixture, 'done-to-return')?.getAttribute('href')).toBe('/steuererklaerung/r1');
  });
});

describe('FilingWizard (Schritte)', () => {
  it('führt vor und zurück, zeigt den Fortschritt und behält, was eingetragen ist', async () => {
    const { http, create } = setup(FilingWizard);
    const fixture = create();
    await fixture.whenStable();
    http.match('/api/tax-profiles').forEach((r) => r.flush({ profiles: [], unassignedAccounts: [], years: [] }));
    flushOverview(http, { years: [2025] });
    await fixture.whenStable();
    expect([text(fixture, 'step-note'), el(fixture, 'back')]).toEqual(['Schritt 1 von 4', null]);
    for (const id of ['next-1', 'next-2']) {
      el(fixture, id)!.click();
      await fixture.whenStable();
    }
    expect(text(fixture, 'step-note')).toBe('Schritt 3 von 4');
    const name = () => el(fixture, 'name') as HTMLInputElement;
    name().value = 'Kim Muster';
    name().dispatchEvent(new Event('input'));
    el(fixture, 'back')!.click();
    await fixture.whenStable();
    expect(name().closest('[hidden]')).not.toBeNull();
    el(fixture, 'next-2')!.click();
    await fixture.whenStable();
    expect([name().value, name().closest('[hidden]')]).toEqual(['Kim Muster', null]);
  });
});

describe('FilingWizard (Hochladen)', () => {
  it('geht erst weiter, wenn hochgeladene Dateien übernommen oder verworfen sind', async () => {
    const { http, create } = setup(FilingWizard);
    const fixture = create();
    await fixture.whenStable();
    http.match('/api/tax-profiles').forEach((r) => r.flush({ profiles: [], unassignedAccounts: [], years: [] }));
    flushOverview(http, { accountStats: [], years: [] });
    await fixture.whenStable();
    const nextButton = () => el(fixture, 'next-1') as HTMLButtonElement;
    expect(nextButton().disabled).toBe(false);

    const picker = el(fixture, 'batch-files') as HTMLInputElement;
    Object.defineProperty(picker, 'files', { value: [new File(['a'], 'x.csv')] });
    picker.dispatchEvent(new Event('change'));
    http.expectOne('/api/imports/batch').flush([{
      fileName: 'x.csv', source: 'bitvavo-csv', accountId: 'b1', account: 'Bitvavo', accountCreated: true, skipped: null, error: null,
      run: { id: 'r1', source: 'bitvavo-csv', fileName: 'x.csv', accountId: 'b1', status: 'Pending', createdAtUtc: '', committedAtUtc: null, report: { rowsRead: 1, new: 1, duplicates: 0, needsReview: 0, errors: [], unknownTypes: [], warnings: [] } },
    }]);
    await fixture.whenStable();
    expect(nextButton().disabled).toBe(true);
    expect(el(fixture, 'waiting')).not.toBeNull();

    (el(fixture, 'batch-commit') as HTMLButtonElement).click();
    http.expectOne('/api/imports/batch/commit').flush({ committed: [], unchanged: [] });
    await fixture.whenStable();
    expect(nextButton().disabled).toBe(false);
  });
});
