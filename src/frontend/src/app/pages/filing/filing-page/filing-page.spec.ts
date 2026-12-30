import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { FilingPage } from './filing-page';
import { el, flushOverview, setup, text } from '../../../testing';
import { FilingDetail } from '../../../core/api/models';

const detail = (over: Partial<FilingDetail> = {}): FilingDetail => ({
  id: 'f1', year: 2025, label: 'Steuererklärung 2025', taxpayerName: 'Erika Muster', createdAtUtc: '2026-11-28T10:00:00Z',
  request: { year: 2025, lossCarryForwardInEur: 0 }, ruleSet: 'DE-23EStG@2026.1', inputHash: 'abc', dataChanged: false,
  result: {
    summary: {
      year: 2025, lawRuleSet: 'DE-23EStG', lawVersion: '2026.1',
      section23: { proceedsEur: 0, costEur: 0, feesEur: 0, gainsEur: 0, lossesEur: 0, netEur: 196.25, freigrenzeEur: 1000, belowFreigrenze: true, lossCarryInEur: 0, lossUsedEur: 0, taxableEur: 0, lossCarryOutEur: 0, taxFreeAfterPeriodNetEur: 0 },
      section22: { incomeEur: 0, expensesEur: 0, netEur: 0, freigrenzeEur: 256, belowFreigrenze: true, taxableEur: 0 },
      futures: { realizedGainsEur: 0, realizedLossesEur: 0, fundingNetEur: 0, tradingFeesEur: 0, liquidationEur: 0, netEur: 0, records: 0 },
      openFindings: [],
    },
    counts: { lots: 0, disposals: 0, incomes: 0, futuresRecords: 0, transfers: 0, findings: 0, transactions: 0 },
    byAccount: [
      { accountId: 'b1', account: 'Bitget', disposals: 0, section23NetEur: 0, incomes: 0, incomeEur: 0, futuresRecords: 1200, futuresNetEur: -1234.56 },
      { accountId: 't1', account: 'Trade Republic', disposals: 7, section23NetEur: 196.25, incomes: 0, incomeEur: 0, futuresRecords: 0, futuresNetEur: 0 },
    ],
    findings: 0, isDraft: false,
  },
  ...over,
});

function create(query: Record<string, string> = {}) {
  const { http, create } = setup(FilingPage, [
    { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: 'f1' }), queryParamMap: convertToParamMap(query) } } },
  ]);
  const fixture = create();
  return { http, fixture };
}

describe('FilingPage', () => {
  it('zeigt den gespeicherten Krypto-Report mit Downloads und Bestätigung nach dem Speichern', async () => {
    const { http, fixture } = create({ neu: '1' });
    http.expectOne('/api/tax/filings/f1').flush(detail());
    await fixture.whenStable();

    // Alte Reports ohne eigene Bezeichnung hießen „Steuererklärung <Jahr>“.
    expect(text(fixture, 'title')).toBe('Krypto-Report 2025');
    expect(text(fixture, 'final')).toContain('Gespeichert.');
    expect(el(fixture, 'to-return')?.getAttribute('href')).toBe('/steuererklaerung');
    expect(el(fixture, 'pdf')?.getAttribute('href')).toBe('/api/tax/filings/f1/pdf');
    expect(el(fixture, 'xlsx')?.getAttribute('href')).toBe('/api/tax/filings/f1/xlsx');
    expect(el(fixture, 'csv')?.getAttribute('href')).toBe('/api/tax/filings/f1/csv');
    expect(el(fixture, 'zip')?.getAttribute('href')).toBe('/api/tax/filings/f1/zip');
    expect(el(fixture, 'account-pdf-Bitget')?.getAttribute('href')).toBe('/api/tax/filings/f1/pdf?account=b1');
    expect(el(fixture, 'account-pdf-Trade Republic')?.getAttribute('href')).toBe('/api/tax/filings/f1/pdf?account=t1');
    expect(el(fixture, 'final')).not.toBeNull();
    expect(el(fixture, 'changed')).toBeNull();
    expect(el(fixture, 'reported')).toBeNull();
  });

  it('zeigt ab 2026 die Summen zum Vergleich mit den Meldungen der Börsen, ohne Kurs nie 0 €', async () => {
    const { http, fixture } = create();
    http.expectOne('/api/tax/filings/f1').flush(detail({ year: 2026 }));
    http.expectOne('/api/tax/filings/f1/reported').flush([
      { accountId: 'b1', account: 'Bitget', asset: 'BTC', kind: 'BoughtForFiat', label: 'Gekauft', count: 2, quantity: 0.3, valueEur: 14000 },
      { accountId: 'b1', account: 'Bitget', asset: 'XYZ', kind: 'TransferredIn', label: 'Eingegangen', count: 1, quantity: 5, valueEur: null },
    ]);
    await fixture.whenStable();

    expect(text(fixture, 'reported')).toContain('Bitget');
    expect(text(fixture, 'reported')).toContain('14.000,00 €');
    expect(text(fixture, 'reported')).toContain('unbekannt');
  });

  it('weist auf geänderte Daten hin und bietet „Neu berechnen“ an', async () => {
    const { http, fixture } = create();
    http.expectOne('/api/tax/filings/f1').flush(detail({ dataChanged: true }));
    await fixture.whenStable();

    expect(el(fixture, 'changed')).not.toBeNull();
    expect(el(fixture, 'redo')?.getAttribute('href')).toBe('/meldung/neu?ersetzt=f1');
  });

  it('führt bei einem Entwurf direkt zu den offenen Punkten', async () => {
    const { http, fixture } = create();
    const f = detail();
    http.expectOne('/api/tax/filings/f1').flush({ ...f, result: { ...f.result, findings: 1, isDraft: true } });
    await fixture.whenStable();

    expect(text(fixture, 'draft')).toContain('1 Punkt ist noch offen');
    expect(el(fixture, 'to-review')?.getAttribute('href')).toBe('/meldung/neu?ersetzt=f1&schritt=pruefen');
    expect(el(fixture, 'final')).toBeNull();
  });

  it('löscht den Report nach Rückfrage und kehrt zur Übersicht zurück', async () => {
    const { http, fixture } = create();
    http.expectOne('/api/tax/filings/f1').flush(detail());
    await fixture.whenStable();

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    (el(fixture, 'delete') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/tax/filings/f1').flush(null);
    flushOverview(http);
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/steuer']);
    confirm.mockRestore();
  });
});
