import { HomePage } from './home-page';
import { el, flushOverview, setup, text } from '../testing';
import { FilingListItem } from '../api/models';

const filing = (over: Partial<FilingListItem> = {}): FilingListItem => ({
  id: 'f1', year: 2025, label: 'Steuererklärung 2025', taxpayerName: 'Erika Muster', createdAtUtc: '2026-11-28T10:00:00Z',
  isDraft: false, findings: 0, section23NetEur: 161.5, section23TaxableEur: 0, section22TaxableEur: 0, futuresNetEur: -1868.48, accounts: 2,
  dataChanged: false, ...over,
});

describe('HomePage', () => {
  it('ohne Meldungen erklärt sie den Einstieg', async () => {
    const { http, create } = setup(HomePage);
    const fixture = create();
    flushOverview(http);
    http.expectOne('/api/tax/filings').flush([]);
    await fixture.whenStable();

    expect(text(fixture, 'empty')).toContain('Noch keine Steuermeldung');
    expect(el(fixture, 'new')?.getAttribute('href')).toBe('/meldung/neu');
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('a[href="/meldung/neu"]').length).toBe(1);
  });

  it('listet gespeicherte Meldungen mit Status, Zahlen, Downloads und Hinweis auf geänderte Daten', async () => {
    const { http, create } = setup(HomePage);
    const fixture = create();
    flushOverview(http);
    http.expectOne('/api/tax/filings').flush([filing(), filing({ id: 'f2', year: 2024, label: null, isDraft: true, findings: 13, dataChanged: true })]);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('a[href="/meldung/neu"]').length).toBe(1);
    const first = el(fixture, 'filing-f1')!;
    expect(first.textContent).toContain('Steuererklärung 2025');
    expect(first.textContent).toContain('Vollständig');
    expect(first.textContent).toContain('-1.868,48');
    expect(first.querySelector('[data-testid="pdf"]')?.getAttribute('href')).toBe('/api/tax/filings/f1/pdf');
    expect(first.querySelector('[data-testid="zip"]')?.getAttribute('href')).toBe('/api/tax/filings/f1/zip');
    expect(first.querySelector('[data-testid="changed"]')).toBeNull();

    const second = el(fixture, 'filing-f2')!;
    expect(second.textContent).toContain('Steuererklärung 2024');
    expect(second.textContent).toContain('Entwurf · 13 offen');
    expect(second.querySelector('[data-testid="changed"]')).not.toBeNull();
    expect(second.querySelector('[data-testid="changed"] a')?.getAttribute('href')).toBe('/meldung/neu?ersetzt=f2');
  });

  it('löscht eine Meldung nach Rückfrage', async () => {
    const { http, create } = setup(HomePage);
    const fixture = create();
    flushOverview(http);
    http.expectOne('/api/tax/filings').flush([filing()]);
    await fixture.whenStable();

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    (el(fixture, 'filing-f1')!.querySelector('[data-testid="delete"]') as HTMLButtonElement).click();
    expect(confirm).toHaveBeenCalled();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/tax/filings/f1').flush(null);
    http.expectOne('/api/tax/filings').flush([]);
    await fixture.whenStable();

    expect(el(fixture, 'empty')).not.toBeNull();
    confirm.mockRestore();
  });
});
