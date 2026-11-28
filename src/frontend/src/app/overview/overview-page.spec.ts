import { TestBed } from '@angular/core/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeDe from '@angular/common/locales/de';
import { HttpTestingController } from '@angular/common/http/testing';
import { OverviewPage } from './overview-page';
import { el, flushOverview, setup, text } from '../testing';

registerLocaleData(localeDe);

const summary = (year: number) => ({
  year,
  lawRuleSet: 'DE-23EStG',
  lawVersion: '2026.1',
  section23: {
    proceedsEur: 2643.01, costEur: 2477.51, feesEur: 4, gainsEur: 289.35, lossesEur: 127.85, netEur: 161.5, freigrenzeEur: 1000,
    belowFreigrenze: true, lossCarryInEur: 0, lossUsedEur: 0, taxableEur: 0, lossCarryOutEur: 0, taxFreeAfterPeriodNetEur: 0,
  },
  section22: { incomeEur: 0, expensesEur: 0, netEur: 0, freigrenzeEur: 256, belowFreigrenze: true, taxableEur: 0 },
  futures: { realizedGainsEur: 0, realizedLossesEur: 0, fundingNetEur: 0, tradingFeesEur: 0, liquidationEur: 0, netEur: -1868.48, records: 4970 },
  openFindings: [],
});

const run = (year: number, findings: number) => ({
  id: 'r1', year, createdAtUtc: '2026-10-20T10:00:00Z', ruleSet: 'DE-23EStG@2026.1', inputHash: 'abcdef0123456789',
  inputUnchanged: false,
  counts: { lots: 1, disposals: 1, incomes: 0, futuresRecords: 0, transfers: 0, findings, transactions: 5 },
  summary: summary(year), findings: [], diffToPrevious: null, isDraft: findings > 0,
});

const report = (year: number) => ({
  year,
  rows: [{
    asset: 'SOL', account: 'Trade Republic', quantity: 3.021854, acquired: '2024-11-05', disposed: '2025-01-04', holdingDays: 60,
    costEur: 466.05, proceedsEur: 629.93, feeEur: 0.85, gainEur: 163.03, taxable: true, treatment: 'Section23Taxable', priceSource: 'EUR', transactionId: 'tr:1',
  }],
  taxableGainEur: 163.03, taxableLossEur: 0, taxableNetEur: 163.03, taxFreeNetEur: 0,
});

function answer(http: HttpTestingController, year: number, findings = 0): void {
  const req = http.expectOne('/api/tax/runs');
  expect(req.request.body.year).toBe(year);
  req.flush(run(year, findings));
  http.expectOne((r) => r.url === `/api/tax/years/${year}/disposals`).flush(report(year));
}

describe('OverviewPage (Steuerreport)', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [{ provide: LOCALE_ID, useValue: 'de' }] });
  });

  it('wählt das jüngste Jahr mit Daten, rechnet sofort und zeigt Summen und Downloads', async () => {
    const { http, create } = setup(OverviewPage);
    const fixture = create();
    flushOverview(http, { years: [2024, 2025], transactions: 10 });
    await fixture.whenStable();
    answer(http, 2025);
    await fixture.whenStable();

    expect(el(fixture, 'year-2025')!.classList).toContain('selected');
    expect(text(fixture, 'net')).toContain('161,50');
    expect(text(fixture, 'taxable')).toContain('0,00');
    expect(text(fixture, 'futures-net')).toContain('-1.868,48');
    expect(el(fixture, 'final')).not.toBeNull();
    expect(text(fixture, 'disposals')).toContain('04.01.2025');
    expect(el(fixture, 'pdf')?.getAttribute('href')).toBe('/api/reports/2025/pdf?reform=false');
    expect(el(fixture, 'xlsx')?.getAttribute('href')).toBe('/api/reports/2025/xlsx?reform=false');
    expect(el(fixture, 'csv')?.getAttribute('href')).toBe('/api/reports/2025/csv?reform=false');
  });

  it('rechnet ein anderes Jahr per Klick und kennzeichnet Entwürfe', async () => {
    const { http, create } = setup(OverviewPage);
    const fixture = create();
    flushOverview(http, { years: [2024, 2025], transactions: 10 });
    await fixture.whenStable();
    answer(http, 2025);
    await fixture.whenStable();

    (el(fixture, 'year-2024') as HTMLButtonElement).click();
    answer(http, 2024, 14);
    await fixture.whenStable();

    expect(text(fixture, 'draft')).toContain('14');
    expect(el(fixture, 'pdf')?.getAttribute('href')).toBe('/api/reports/2024/pdf?reform=false');
  });

  it('gibt den Namen für das Deckblatt in den Download-Adressen mit', async () => {
    const { http, create } = setup(OverviewPage);
    const fixture = create();
    flushOverview(http, { years: [2025], transactions: 10 });
    await fixture.whenStable();
    answer(http, 2025);
    await fixture.whenStable();

    const input = (fixture.nativeElement as HTMLElement).querySelector('input[name="taxpayer"]') as HTMLInputElement;
    input.value = 'Erika Muster';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    expect(el(fixture, 'pdf')?.getAttribute('href')).toBe('/api/reports/2025/pdf?reform=false&name=Erika+Muster');
  });

  it('zeigt Fehlermeldungen der API', async () => {
    const { http, create } = setup(OverviewPage);
    const fixture = create();
    flushOverview(http, { years: [2025], transactions: 10 });
    await fixture.whenStable();
    http.expectOne('/api/tax/runs').flush({ detail: 'Steuerjahr außerhalb des gültigen Bereichs.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('außerhalb');
  });
});
