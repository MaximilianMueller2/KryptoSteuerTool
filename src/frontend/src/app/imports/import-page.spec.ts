import { ImportPage } from './import-page';
import { el, flushOverview, setup, text } from '../testing';

const tr = { id: 'a1', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE', subAccount: null };
const bitget = { id: 'b1', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC', subAccount: null };
const run = (status: string) => ({
  id: 'i1', source: 'traderepublic-csv', fileName: 'export.csv', accountId: 'a1', status,
  createdAtUtc: '2026-10-20T10:00:00Z', committedAtUtc: null,
  report: { rowsRead: 753, new: 773, duplicates: 0, needsReview: 13, errors: [], unknownTypes: [], warnings: ['Hinweis'] },
});

function chooseFile(fixture: Parameters<typeof el>[0], name = 'export.csv'): void {
  const input = el(fixture, 'file') as HTMLInputElement;
  Object.defineProperty(input, 'files', { value: [new File(['a;b'], name, { type: 'text/csv' })] });
  input.dispatchEvent(new Event('change'));
}

describe('ImportPage', () => {
  it('bietet fehlende Plattformen als Konto an und wählt das neue Konto aus', async () => {
    const { http, create } = setup(ImportPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'no-accounts')).not.toBeNull();
    (el(fixture, 'preset-TradeRepublic') as HTMLButtonElement).click();
    const post = http.expectOne((r) => r.method === 'POST' && r.url === '/api/accounts');
    expect(post.request.body.platform).toBe('TradeRepublic');
    post.flush(tr);
    http.expectOne((r) => r.method === 'GET' && r.url === '/api/accounts').flush([tr]);
    await fixture.whenStable();

    expect(el(fixture, 'no-accounts')).toBeNull();
    expect(el(fixture, 'preset-TradeRepublic')).toBeNull();
    expect(el(fixture, 'preset-Bitget')).not.toBeNull();
    expect((el(fixture, 'accounts')!.querySelector('.choice.selected') as HTMLElement).textContent).toContain('Trade Republic');
  });

  it('prüft die Datei, zeigt das Ergebnis und übernimmt es', async () => {
    const { http, create } = setup(ImportPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr]);
    flushOverview(http);
    await fixture.whenStable();

    chooseFile(fixture);
    await fixture.whenStable();
    expect(text(fixture, 'file-name')).toBe('export.csv');

    (el(fixture, 'preview') as HTMLButtonElement).click();
    const preview = http.expectOne('/api/imports');
    expect((preview.request.body as FormData).get('accountId')).toBe('a1');
    expect((preview.request.body as FormData).has('source')).toBe(false);
    preview.flush(run('Pending'));
    flushOverview(http);
    await fixture.whenStable();

    expect(text(fixture, 'report')).toContain('773');
    expect(el(fixture, 'committed')).toBeNull();

    (el(fixture, 'commit') as HTMLButtonElement).click();
    http.expectOne('/api/imports/i1/commit').flush(run('Committed'));
    flushOverview(http, { transactions: 773 });
    await fixture.whenStable();

    expect(text(fixture, 'committed')).toContain('773 Buchungen übernommen');
    expect(el(fixture, 'commit')).toBeNull();
  });

  it('schlägt das Konto anhand des Dateinamens vor', async () => {
    const { http, create } = setup(ImportPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr, bitget]);
    flushOverview(http);
    await fixture.whenStable();

    chooseFile(fixture, 'Exported_USDT-M_Futures_transactions.csv');
    await fixture.whenStable();

    expect((el(fixture, 'accounts')!.querySelector('.choice.selected') as HTMLElement).textContent).toContain('Bitget');
  });

  it('verwirft eine Vorschau und zeigt die Importliste', async () => {
    const { http, create } = setup(ImportPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr]);
    flushOverview(http, {
      imports: [{ id: 'i1', source: 'traderepublic-csv', fileName: 'export.csv', accountId: 'a1', account: 'Trade Republic', status: 'Pending', createdAtUtc: '2026-11-28T10:00:00Z', new: 773 }],
    });
    await fixture.whenStable();
    expect(text(fixture, 'history')).toContain('nicht übernommen');

    chooseFile(fixture);
    await fixture.whenStable();
    (el(fixture, 'preview') as HTMLButtonElement).click();
    http.expectOne('/api/imports').flush(run('Pending'));
    flushOverview(http);
    await fixture.whenStable();

    (el(fixture, 'discard') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/imports/i1').flush(null);
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'report')).toBeNull();
  });

  it('zeigt Fehler der Prüfung', async () => {
    const { http, create } = setup(ImportPage);
    const fixture = create();
    http.expectOne('/api/accounts').flush([tr]);
    flushOverview(http);
    await fixture.whenStable();
    chooseFile(fixture);
    await fixture.whenStable();
    (el(fixture, 'preview') as HTMLButtonElement).click();
    http.expectOne('/api/imports').flush({ detail: 'Kein Importer erkennt diese Datei.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('Kein Importer');
  });
});
