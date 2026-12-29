import { TaxOverview } from './tax-overview';
import { el, flushOverview, setup, text } from '../../testing';
import { FilingListItem, Overview, ProfileCard } from '../../core/api/models';

const last = new Date().getFullYear() - 1;
const filing = (over: Partial<FilingListItem> = {}): FilingListItem => ({
  id: 'f1', year: last, label: `Steuererklärung ${last}`, taxpayerName: 'Erika Muster', createdAtUtc: '2026-11-28T10:00:00Z',
  isDraft: false, findings: 0, section23NetEur: 196.25, section23TaxableEur: 0, section22TaxableEur: 0, futuresNetEur: -1234.56, accounts: 2,
  dataChanged: false, ...over,
});
const person = (returns: ProfileCard['returns'] = []): ProfileCard => ({
  id: 'p1', kind: 'Person', displayName: 'Erika Muster', readable: true, maskedTaxId: null, maskedTaxNumber: null, taxOffice: null, legalForm: null, missing: [], accounts: [], returns,
});

async function open(overview: Partial<Overview>, filings: FilingListItem[], profiles: ProfileCard[]) {
  const { http, create } = setup(TaxOverview);
  const fixture = create();
  flushOverview(http, overview);
  http.expectOne('/api/tax/filings').flush(filings);
  http.expectOne('/api/tax-profiles').flush({ profiles, unassignedAccounts: [], years: [] });
  await fixture.whenStable();
  const step = (id: string) => el(fixture, 'step-' + id)!;
  return { http, fixture, step, href: (id: string) => step(id).querySelector('[data-testid="go"]')?.getAttribute('href') };
}
const withData = { years: [last - 1, last], accounts: 1, transactions: 1234 };

describe('TaxOverview', () => {
  it('führt am Anfang zum Hochladen und zeigt keine leere Liste', async () => {
    const { fixture, step, href } = await open({}, [], []);
    expect(step('data').classList).toContain('next');
    expect(step('data').textContent).toContain('Noch keine Daten');
    expect(href('data')).toBe('/konten');
    expect(href('return')).toBe('/steuererklaerung/profil/neu');
    expect(el(fixture, 'filings')).toBeNull();
  });

  it('hebt mit Daten das Prüfen hervor', async () => {
    const { step, href } = await open(withData, [], []);
    expect(step('data').classList).toContain('done');
    expect(step('data').textContent).toContain('1 Konto, 1.234 Buchungen');
    expect(step('crypto').classList).toContain('next');
    expect(href('crypto')).toBe(`/meldung/neu?jahr=${last}`);
  });

  it('springt bei einem Entwurf direkt zu den offenen Punkten', async () => {
    const { step, href } = await open(withData, [filing({ isDraft: true, findings: 1 })], []);
    expect(step('crypto').textContent).toContain('1 Punkt noch offen');
    expect(href('crypto')).toBe('/meldung/neu?ersetzt=f1&schritt=pruefen');
  });

  it('geht nach dem Report mit der Steuererklärung weiter; für den Stand zählt der neueste Report', async () => {
    const old = filing({ id: 'f0', isDraft: true, findings: 3, createdAtUtc: '2026-01-01T00:00:00Z' });
    const { step, href } = await open(withData, [old, filing()], [person([{ id: 'r1', year: last, updatedAtUtc: '', submittedAtUtc: null }])]);
    expect(step('crypto').classList).toContain('done');
    expect(step('return').classList).toContain('next');
    expect(step('return').textContent).toContain('In Arbeit');
    expect(href('return')).toBe('/steuererklaerung/r1');
  });

  it('wechselt das Jahr', async () => {
    const { fixture, step } = await open(withData, [filing()], []);
    (el(fixture, `year-${last - 1}`) as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(step('crypto').textContent).toContain('Noch nicht geprüft');
  });

  it('listet gespeicherte Reports mit Stand, Zahlen, Download und Hinweis auf neue Daten', async () => {
    const { fixture } = await open(withData, [filing(), filing({ id: 'f2', year: 2024, label: null, isDraft: true, findings: 13, dataChanged: true })], []);
    const first = el(fixture, 'filing-f1')!;
    expect(first.textContent).toContain(`Krypto-Report ${last}`);
    expect(first.textContent).toContain('Vollständig');
    expect(first.textContent).toContain('-1.234,56');
    expect(first.querySelector('[data-testid="zip"]')?.getAttribute('href')).toBe('/api/tax/filings/f1/zip');
    expect(first.querySelector('[data-testid="changed"]')).toBeNull();

    const second = el(fixture, 'filing-f2')!;
    expect(second.textContent).toContain('Krypto-Report 2024');
    expect(second.textContent).toContain('Entwurf · 13 offen');
    expect(second.querySelector('[data-testid="changed"] a')?.getAttribute('href')).toBe('/meldung/neu?ersetzt=f2');
  });

  it('löscht einen Report nach Rückfrage', async () => {
    const { http, fixture } = await open(withData, [filing()], []);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    (el(fixture, 'filing-f1')!.querySelector('[data-testid="delete"]') as HTMLButtonElement).click();
    expect(confirm).toHaveBeenCalled();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/tax/filings/f1').flush(null);
    http.expectOne('/api/tax/filings').flush([]);
    await fixture.whenStable();
    expect(text(fixture, 'filings')).toBe('');
    confirm.mockRestore();
  });
});
