import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeDe from '@angular/common/locales/de';
import { FilingWizard } from './filing-wizard';
import { el, flushOverview, text } from '../testing';

registerLocaleData(localeDe);

const summary = {
  year: 2025, lawRuleSet: 'DE-23EStG', lawVersion: '2026.1',
  section23: { proceedsEur: 2643.01, costEur: 2477.51, feesEur: 4, gainsEur: 289.35, lossesEur: 127.85, netEur: 161.5, freigrenzeEur: 1000, belowFreigrenze: true, lossCarryInEur: 0, lossUsedEur: 0, taxableEur: 0, lossCarryOutEur: 0, taxFreeAfterPeriodNetEur: 0 },
  section22: { incomeEur: 0, expensesEur: 0, netEur: 0, freigrenzeEur: 256, belowFreigrenze: true, taxableEur: 0 },
  futures: { realizedGainsEur: 0, realizedLossesEur: 0, fundingNetEur: 0, tradingFeesEur: 0, liquidationEur: 0, netEur: -1868.48, records: 4970 },
  openFindings: [],
};
const preview = (findings: number) => ({
  id: '00000000-0000-0000-0000-000000000000', year: 2025, createdAtUtc: '2026-11-28T10:00:00Z', ruleSet: 'DE-23EStG@2026.1', inputHash: 'abc', inputUnchanged: false,
  counts: { lots: 1, disposals: 19, incomes: 0, futuresRecords: 4970, transfers: 0, findings, transactions: 5782 },
  summary, findings: [], diffToPrevious: null, isDraft: findings > 0,
  byAccount: [
    { accountId: 'b1', account: 'Bitget', disposals: 0, section23NetEur: 0, incomes: 0, incomeEur: 0, futuresRecords: 4970, futuresNetEur: -1868.48 },
    { accountId: 'a1', account: 'Trade Republic', disposals: 19, section23NetEur: 161.5, incomes: 0, incomeEur: 0, futuresRecords: 0, futuresNetEur: 0 },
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
    http.match((r) => r.url === '/api/review').forEach((r) => r.flush({ open: [], decisions: [] }));
    flushOverview(http, { years: [2024, 2025], transactions: 5782 });
  }

  it('führt durch alle Schritte, zeigt die Zusammenfassung mit Aufschlüsselung und speichert die Meldung', async () => {
    const fixture = TestBed.createComponent(FilingWizard);
    document.body.appendChild(fixture.nativeElement);
    flushOverview(http, { years: [2024, 2025], transactions: 5782 });
    await fixture.whenStable();

    (el(fixture, 'year-2025') as HTMLButtonElement).click();
    const name = el(fixture, 'name') as HTMLInputElement;
    name.value = 'Erika Muster';
    name.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    for (const id of ['next-1', 'next-2', 'next-3', 'next-4']) {
      await next(fixture, id);
      answerStepRequests();
      await fixture.whenStable();
    }
    const loss = el(fixture, 'loss') as HTMLInputElement;
    loss.value = '120';
    loss.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await next(fixture, 'next-5');

    const req = http.expectOne('/api/tax/preview');
    expect(req.request.body).toEqual({ year: 2025, applyReform2027: false, lossCarryForwardInEur: 120, otherPrivateSalesGainEur: 0, section22ExpensesEur: 0 });
    req.flush(preview(0));
    await fixture.whenStable();

    expect(text(fixture, 'inputs')).toContain('Steuererklärung 2025');
    expect(text(fixture, 'inputs')).toContain('Erika Muster');
    expect(text(fixture, 'inputs')).toContain('120,00');
    expect(text(fixture, 'by-account')).toContain('Bitget');
    expect(text(fixture, 'total')).toContain('-1.868,48');
    expect(text(fixture, 'non-crypto')).toContain('Wertpapiere: Käufe und Verkäufe');
    expect(text(fixture, 'non-crypto')).toContain('1.250,50');
    expect(text(fixture, 'save')).toContain('Steuermeldung speichern');

    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    (el(fixture, 'save') as HTMLButtonElement).click();
    const save = http.expectOne('/api/tax/filings');
    expect(save.request.body).toEqual({
      request: { year: 2025, applyReform2027: false, lossCarryForwardInEur: 120, otherPrivateSalesGainEur: 0, section22ExpensesEur: 0 },
      label: 'Steuererklärung 2025',
      taxpayerName: 'Erika Muster',
    });
    save.flush({ id: 'f1' });
    flushOverview(http);
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/meldung', 'f1'], { queryParams: { neu: 1 } });
    fixture.nativeElement.remove();
  });

  it('speichert mit offenen Punkten als Entwurf und springt über „Ändern“ zurück', async () => {
    const fixture = TestBed.createComponent(FilingWizard);
    document.body.appendChild(fixture.nativeElement);
    flushOverview(http, { years: [2025], transactions: 10 });
    await fixture.whenStable();

    for (const id of ['next-1', 'next-2', 'next-3', 'next-4', 'next-5']) {
      await next(fixture, id);
      answerStepRequests();
      await fixture.whenStable();
    }
    http.expectOne('/api/tax/preview').flush(preview(13));
    await fixture.whenStable();

    expect(text(fixture, 'draft')).toContain('13 offene Punkte');
    expect(text(fixture, 'save')).toContain('Als Entwurf speichern');

    const change = [...el(fixture, 'inputs')!.querySelectorAll('button')].find((b) => b.parentElement?.textContent?.includes('Verlustvortrag'))!;
    change.click();
    await fixture.whenStable();
    expect(el(fixture, 'loss')).not.toBeNull();
    expect((el(fixture, 'loss')!.closest('[role="tabpanel"]') as HTMLElement).getAttribute('aria-expanded') ?? 'true').not.toBe('false');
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
    http.match((r) => r.url === '/api/review').forEach((r) => r.flush({ open: [], decisions: [] }));
    flushOverview(http, { years: [2025], transactions: 10 });
  }

  it('ersetzt beim Neu-Erstellen die alte Meldung erst nach erfolgreichem Speichern', async () => {
    const fixture = TestBed.createComponent(FilingWizard);
    document.body.appendChild(fixture.nativeElement);
    http.expectOne('/api/tax/filings/old').flush({
      id: 'old', year: 2025, label: 'Steuererklärung 2025', taxpayerName: 'Erika Muster', createdAtUtc: '2026-11-01T10:00:00Z',
      request: { year: 2025, lossCarryForwardInEur: 80, accountIds: ['a1'] }, ruleSet: 'x', inputHash: 'h', dataChanged: true,
      result: { summary, counts: preview(0).counts, byAccount: [], findings: 0, isDraft: false },
    });
    flushOverview(http, { years: [2025], transactions: 10 });
    await fixture.whenStable();

    for (const id of ['next-1', 'next-2', 'next-3', 'next-4', 'next-5']) {
      await next(fixture, id);
      answerStepRequests();
      await fixture.whenStable();
    }
    const req = http.expectOne('/api/tax/preview');
    expect(req.request.body.lossCarryForwardInEur).toBe(80);
    expect(req.request.body.accountIds).toEqual(['a1']);
    req.flush(preview(0));
    await fixture.whenStable();

    expect(text(fixture, 'save')).toContain('ersetzen');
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
