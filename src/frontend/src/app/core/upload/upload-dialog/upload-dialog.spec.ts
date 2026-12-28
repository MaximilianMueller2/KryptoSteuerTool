import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA } from '@angular/material/dialog';
import { el, flushOverview, setup } from '../../../testing';
import { ConnectionStore } from '../../stores/connection-store';
import { UploadDialog } from './upload-dialog';

describe('Fenster zum Hochladen', () => {
  const run = { id: 'r1', report: { new: 2, duplicates: 0, needsReview: 0, errors: [], unknownTypes: [], warnings: [] } };
  const result = { fileName: 'export.csv', source: 'bitvavo-csv', accountId: 'a', account: 'Bitvavo', accountCreated: false, run, skipped: null, error: null };

  async function open() {
    const { http, create } = setup(UploadDialog, [{ provide: MAT_DIALOG_DATA, useValue: [{ file: new File(['x'], 'export.csv'), path: 'export.csv' }] }]);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne('/api/accounts').flush([]);
    return { http, fixture };
  }

  it('prüft abgelegte Dateien sofort und meldet neue Buchungen an alle Seiten', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/imports/batch').flush([result]);
    await fixture.whenStable();
    const store = TestBed.inject(ConnectionStore);
    el(fixture, 'batch-commit')!.click();
    http.expectOne('/api/imports/batch/commit').flush({ committed: [run], unchanged: [] });
    flushOverview(http);
    expect(store.finished()).toBe(1);
    fixture.destroy();
    http.expectNone((r) => r.method === 'DELETE');
  });

  it('verwirft die Vorschau, wenn man ohne Übernehmen schließt, auch wenn sie erst danach fertig wird', async () => {
    const first = await open();
    first.http.expectOne('/api/imports/batch').flush([result]);
    first.fixture.destroy();
    first.http.expectOne((r) => r.method === 'DELETE' && r.url.endsWith('/r1')).flush(null);
    TestBed.resetTestingModule();
    const { http, fixture } = await open();
    const late = http.expectOne('/api/imports/batch');
    fixture.destroy();
    late.flush([result]);
    http.expectOne((r) => r.method === 'DELETE' && r.url.endsWith('/r1')).flush(null);
  });
});
