import { SecurityDepot, SecurityQuestion, SecuritySale, SecurityYear, SecurityYearValues } from '../../core/api/securities-api';
import { el, setup, text } from '../../testing';
import { SecuritiesPage } from './securities-page/securities-page';
import { linesOf, verdict, wording } from './securities-view';

const values = (over: Partial<SecurityYearValues> = {}): SecurityYearValues => ({
  dividends: 0, interest: 0, stockGains: 0, stockLosses: 0, otherGains: 0, otherLosses: 0, funds: [], privateSales: 0, taxWithheld: 0, taxRefunded: 0, unknown: 0,
  stockLossIn: 0, otherLossIn: 0, income: 0, stockGainsWithin: 0, otherLossOut: 0, stockLossOut: 0, ...over,
});
const depot = (over: Partial<SecurityYearValues> = {}, withholdsTax = true): SecurityDepot => ({ accountId: 'a1', account: 'Depot A', withholdsTax, values: values(over), flatTaxEur: 0, bonusEur: 0 });
const question = (over: Partial<SecurityQuestion>): SecurityQuestion => ({ type: 'Kind', accountId: null, assetId: 'p1', transactionId: null, on: null, year: null, quantity: null, amountEur: null, event: null, options: [], ...over });
const year = (over: Partial<SecurityYear> = {}): SecurityYear => ({
  year: 2025, years: [2026, 2025], accounts: [depot({ income: 4000, stockGains: 4000, taxWithheld: 800, taxRefunded: 8.75 })], questions: [], sales: [], incomes: [],
  papers: [{ id: 'p1', isin: 'IE00TEST0001', name: 'Welt ETF', class: 'Etf', kind: 'OtherFund', kindSource: 'Unknown' }], actions: [], given: [], lossOffsetOpen: false, ...over,
});

async function open(view: SecurityYear) {
  const { http, create } = setup(SecuritiesPage);
  const fixture = create();
  http.expectOne((r) => r.url === '/api/tax/securities').flush(view);
  http.match(() => true);
  await fixture.whenStable();
  const type = (id: string, value: string) => { const i = el(fixture, id) as HTMLInputElement; i.value = value; i.dispatchEvent(new Event('input')); fixture.detectChanges(); };
  return { http, fixture, type };
}

describe('Aktien und Fonds', () => {
  it('zeigt zuerst Ergebnis und abgeführte Steuer', async () => {
    const { fixture } = await open(year());
    expect(text(fixture, 'income')).toBe('4.000,00 €');
    expect(text(fixture, 'paid')).toBe('791,25 €');
    expect(el(fixture, 'unpaid')).toBeNull();
    expect(text(fixture, 'depot-state')).toContain('passt zu deinen Buchungen');
    expect(el(fixture, 'needed')).toBeNull();
  });

  it('zeigt einen Verkauf einmal und seine Käufe erst auf Wunsch', async () => {
    const sale = (over: Partial<SecuritySale>): SecuritySale => ({
      bookingId: 'b1', account: 'Depot A', assetId: 'p1', paper: 'Welt ETF', isin: null, kind: 'EquityFund', acquiredOn: '2023-02-01', disposedOn: '2025-03-04', quantity: 1, proceedsEur: 70, feeEur: 0,
      costEur: 60, advanceEur: 0, gainEur: 10, taxFree: false, advanceMissing: false, gap: null, ...over,
    });
    const { fixture } = await open(year({ sales: [sale({}), sale({ acquiredOn: '2023-03-01', costEur: 65, gainEur: 5 }), sale({ bookingId: 'b2', costEur: null, gainEur: null })] }));
    const all = (id: string) => [...fixture.nativeElement.querySelectorAll(`[data-testid="${id}"]`)] as HTMLElement[];
    expect(all('sale').length).toBe(2);
    expect(all('sale')[0].textContent).toMatch(/2 Käufe.*04\.03\.2025.*125,00 €.*140,00 €.*15,00 €/s);
    expect(all('sale')[1].textContent).toContain('unbekannt');
    expect(all('part').length).toBe(0);
    el(fixture, 'parts')!.click();
    await fixture.whenStable();
    expect(all('part').length).toBe(2);
    expect(all('part')[1].textContent).toContain('01.03.2023');
  });

  it('nennt ohne Buchungen den ersten Schritt', async () => {
    const { fixture } = await open(year({ years: [], accounts: [], papers: [] }));
    expect(el(fixture, 'empty')?.querySelector('a')?.getAttribute('href')).toBe('/konten#hochladen');
  });

  it('trennt nötige von freiwilligen Fragen', async () => {
    const q = (needed: boolean, assetId: string) => ({ question: question({ assetId }), needed, account: null, paper: 'Welt ETF' });
    const { fixture } = await open(year({ questions: [q(true, 'p1'), q(false, 'p2')] }));
    expect(text(fixture, 'needed')).toContain('Eine Frage an dich');
    expect(text(fixture, 'optional')).toContain('Eine freiwillige Frage');
  });

  it('speichert einen fehlenden Kauf und lädt dasselbe Jahr neu', async () => {
    const { http, fixture, type } = await open(year({ questions: [{ question: question({ type: 'Purchase', accountId: 'a1', quantity: 2 }), needed: true, account: 'Depot A', paper: 'Welt ETF' }] }));
    const save = el(fixture, 'save') as HTMLButtonElement;
    expect(save.disabled).toBe(true);
    type('bought-on', '2024-03-01'); type('bought-count', '2'); type('bought-cost', '1.234,50');
    expect(save.disabled).toBe(false);
    save.click();
    const put = http.expectOne('/api/tax/securities/answers');
    expect(put.request.body).toEqual({ type: 'Purchase', assetId: 'p1', accountId: 'a1', transactionId: null, year: null, value: { purchases: [{ on: '2024-03-01', quantity: 2, costEur: 1234.5 }] } });
    put.flush(null);
    http.expectOne((r) => r.url === '/api/tax/securities' && r.params.get('year') === '2025').flush(year());
  });

  it('gibt den Kurs eines Fonds für alle Depots an', async () => {
    const { http, fixture, type } = await open(year({ questions: [{ question: question({ type: 'FundPrice', accountId: 'a1', year: 2024 }), needed: true, account: 'Depot A', paper: 'Welt ETF' }] }));
    type('price-start', '80'); type('price-end', '91,20');
    (el(fixture, 'save') as HTMLButtonElement).click();
    expect(http.expectOne('/api/tax/securities/answers').request.body).toMatchObject({ accountId: null, year: 2024, value: { start: 80, end: 91.2 } });
  });

  it('urteilt über die Steuer nur, wenn nichts mehr offen ist', () => {
    expect(verdict(depot({ income: 5000, taxWithheld: 1318.75 }), false).tone).toBe('ok');
    expect(verdict(depot({ income: 100, taxWithheld: 300 }), false).text).toContain('mehr einbehalten');
    expect(verdict(depot({ income: 9000, taxWithheld: 100 }), false).text).toContain('weniger einbehalten');
    expect(verdict(depot({ income: 9000, taxWithheld: 100 }), true).tone).toBe('open');
    expect(verdict(depot({ income: 500 }, false), false).text).toContain('Steuererklärung');
  });

  it('lässt leere Zeilen weg und nennt bei Fonds den steuerfreien Teil', () => {
    const lines = linesOf(depot({ funds: [{ kind: 'EquityFund', distributions: 0, advance: 0, gains: 100, losses: 0, total: 100, taxable: 70 }], stockLosses: 20 }));
    expect(lines.map((l) => [l.label, l.value])).toEqual([['Verluste mit Aktien', -20], ['Aktienfonds', 70]]);
    expect(lines[1].note).toContain('100,00 €');
  });

  it('fragt in ganzen Sätzen', () => {
    const w = wording({ question: question({ type: 'Action', on: '2025-06-02', quantity: -5, event: 'TITLE_EXCHANGE' }), needed: true, account: 'Depot A', paper: 'Muster AG' });
    expect(w.title).toBe('Was geschah am 02.06.2025 mit Muster AG?');
    expect(w.text).toContain('5 Stück wurden ausgebucht bei Depot A');
  });
});
