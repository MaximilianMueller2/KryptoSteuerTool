import { ComponentFixture } from '@angular/core/testing';
import { ImportPanel } from './import-panel';
import { el, setup, text } from '../testing';

const run = (status: string) => ({
  id: 'i1', source: 'traderepublic-csv', fileName: 'export.csv', accountId: 'a1', status,
  createdAtUtc: '2026-10-20T10:00:00Z', committedAtUtc: null,
  report: { rowsRead: 753, new: 773, duplicates: 0, needsReview: 13, errors: [], unknownTypes: [], warnings: ['Hinweis'] },
});

function chooseFile(fixture: ComponentFixture<unknown>): void {
  const input = el(fixture, 'file') as HTMLInputElement;
  Object.defineProperty(input, 'files', { value: [new File(['a;b'], 'export.csv', { type: 'text/csv' })] });
  input.dispatchEvent(new Event('change'));
}

function create() {
  const { http, create } = setup(ImportPanel);
  const fixture = create();
  fixture.componentRef.setInput('accountId', 'a1');
  fixture.componentRef.setInput('accountName', 'Trade Republic');
  let changed = 0;
  fixture.componentInstance.changed.subscribe(() => changed++);
  return { http, fixture, changed: () => changed };
}

describe('ImportPanel', () => {
  it('prüft die Datei für das Konto und übernimmt sie', async () => {
    const { http, fixture, changed } = create();
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('Export-Datei von Trade Republic');

    chooseFile(fixture);
    await fixture.whenStable();
    expect(text(fixture, 'file-name')).toBe('export.csv');

    (el(fixture, 'preview') as HTMLButtonElement).click();
    const preview = http.expectOne('/api/imports');
    expect((preview.request.body as FormData).get('accountId')).toBe('a1');
    expect((preview.request.body as FormData).has('source')).toBe(false);
    preview.flush(run('Pending'));
    await fixture.whenStable();
    expect(text(fixture, 'report')).toContain('773');

    (el(fixture, 'commit') as HTMLButtonElement).click();
    http.expectOne('/api/imports/i1/commit').flush(run('Committed'));
    await fixture.whenStable();

    expect(text(fixture, 'committed')).toContain('773 Buchungen übernommen');
    expect(changed()).toBe(1);
  });

  it('verwirft eine Vorschau', async () => {
    const { http, fixture, changed } = create();
    await fixture.whenStable();
    chooseFile(fixture);
    await fixture.whenStable();
    (el(fixture, 'preview') as HTMLButtonElement).click();
    http.expectOne('/api/imports').flush(run('Pending'));
    await fixture.whenStable();

    (el(fixture, 'discard') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/imports/i1').flush(null);
    await fixture.whenStable();

    expect(el(fixture, 'report')).toBeNull();
    expect(changed()).toBe(1);
  });

  it('zeigt Fehler der Prüfung', async () => {
    const { http, fixture } = create();
    await fixture.whenStable();
    chooseFile(fixture);
    await fixture.whenStable();
    (el(fixture, 'preview') as HTMLButtonElement).click();
    http.expectOne('/api/imports').flush({ detail: 'Kein Importer erkennt diese Datei.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(text(fixture, 'import-error')).toContain('Kein Importer');
  });
});
