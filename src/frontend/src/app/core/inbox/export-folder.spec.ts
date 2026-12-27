import { TestBed } from '@angular/core/testing';
import { FolderWatch } from '../../pages/accounts/batch-import/folder-watch/folder-watch';
import { ConnectionStore } from '../stores/connection-store';
import { el, flushOverview, setup, text } from '../../testing';
import { ExportFolder } from './export-folder';
import { FolderMemory, FolderState } from './folder-memory';

const file = (name: string, lastModified = 1) => new File(['Datum;Betrag'], name, { lastModified });
const report = (o: object = {}) => ({ rowsRead: 3, new: 3, duplicates: 0, needsReview: 0, errors: [], unknownTypes: [], warnings: [], ...o });
const run = (id: string, fileName: string, o: object = {}) => ({ id, source: 'traderepublic-csv', fileName, accountId: 't1', status: 'Pending', createdAtUtc: '', committedAtUtc: null, report: report(o) });
const result = (fileName: string, r: object | null, error: string | null = null) => ({ fileName, source: null, accountId: 't1', account: 'TR', accountCreated: false, skipped: null, error, run: r });
const tick = () => new Promise((r) => setTimeout(r));

function folder(files: File[], permission: PermissionState = 'granted') {
  return {
    name: 'Exporte', files,
    async *values() { for (const f of files) yield { kind: 'file', getFile: () => Promise.resolve(f) }; },
    queryPermission: () => Promise.resolve(permission),
    requestPermission: () => Promise.resolve('granted' as PermissionState),
  };
}

function prepare(picked: ReturnType<typeof folder> | null, saved?: FolderState) {
  const memory = { state: saved, load: () => Promise.resolve(memory.state), save: (s: FolderState) => { memory.state = s; return Promise.resolve(); }, clear: () => { memory.state = undefined; return Promise.resolve(); } };
  Object.assign(window, { showDirectoryPicker: picked ? () => Promise.resolve(picked) : undefined });
  const { http, create } = setup(FolderWatch, [{ provide: FolderMemory, useValue: memory }]);
  return { http, memory, fixture: create(), store: TestBed.inject(ExportFolder) };
}

describe('ExportFolder', () => {
  afterEach(() => { delete (window as { showDirectoryPicker?: unknown }).showDirectoryPicker; });

  it('übernimmt neue Exporte von selbst, nennt unklare Dateien und liest nichts doppelt', async () => {
    const files = [file('tr.csv'), file('haushalt.csv'), file('urlaub.zip'), file('foto.jpg')];
    const { http, memory, fixture, store } = prepare(folder(files));
    await fixture.whenStable();
    const finished = TestBed.inject(ConnectionStore).finished();
    (el(fixture, 'folder-choose') as HTMLButtonElement).click();
    await tick();

    const upload = http.expectOne('/api/imports/batch');
    expect((upload.request.body as FormData).getAll('files').map((f) => (f as File).name)).toEqual(['tr.csv', 'haushalt.csv']);
    upload.flush([result('tr.csv', run('r1', 'tr.csv')), result('haushalt.csv', null, 'Dieses Dateiformat kennt die App nicht.')]);
    await tick();
    const commit = http.expectOne('/api/imports/batch/commit');
    expect(commit.request.body).toEqual({ runIds: ['r1'] });
    commit.flush({ committed: [run('r1', 'tr.csv')], unchanged: [] });
    await tick();
    flushOverview(http);
    await fixture.whenStable();

    expect(text(fixture, 'folder-added')).toContain('3 neue Buchungen aus tr.csv');
    expect(text(fixture, 'folder-open')).toContain('haushalt.csv');
    expect(TestBed.inject(ConnectionStore).finished()).toBe(finished + 1);
    expect(memory.state!.seen).toHaveLength(4);

    // Erneutes Öffnen der App: nur die geänderte Datei ist neu.
    await store.start();
    http.expectNone('/api/imports/batch');
    files[0] = file('tr.csv', 2);
    void store.start();
    await tick();
    expect((http.expectOne('/api/imports/batch').request.body as FormData).getAll('files')).toHaveLength(1);
  });

  it('verwirft Vorschauen mit Fehlern statt sie ungefragt zu übernehmen', async () => {
    const { http, fixture, store } = prepare(folder([file('tr.csv')]));
    void store.choose();
    await tick();
    http.expectOne('/api/imports/batch').flush([result('tr.csv', run('r9', 'tr.csv', { errors: ['Zeile 4: Datum fehlt'] }))]);
    await tick();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/imports/r9').flush(null);
    await tick();
    http.expectNone('/api/imports/batch/commit');
    await fixture.whenStable();
    expect(text(fixture, 'folder-open')).toContain('tr.csv');
    expect(el(fixture, 'folder-added')).toBeNull();
  });

  it('merkt sich eine Datei erst, wenn der Server sie gelesen hat', async () => {
    const { http, memory, fixture, store } = prepare(folder([file('tr.csv')]));
    void store.choose();
    await tick();
    http.expectOne('/api/imports/batch').flush({ detail: 'Server startet gerade.' }, { status: 503, statusText: 'x' });
    await tick();
    await fixture.whenStable();
    expect(memory.state!.seen).toEqual([]);
    expect(el(fixture, 'folder-error')).not.toBeNull();
  });

  it('fragt nach einem Neustart mit einem Klick nach der Freigabe', async () => {
    const handle = folder([file('tr.csv')], 'prompt') as unknown as FileSystemDirectoryHandle;
    const { http, fixture, store } = prepare(folder([]), { handle, seen: ['tr.csv|12|1'] });
    await store.start();
    await fixture.whenStable();
    expect(text(fixture, 'folder-watch')).toContain('wieder freigeben');
    (el(fixture, 'folder-allow') as HTMLButtonElement).click();
    await tick();
    await fixture.whenStable();
    expect(text(fixture, 'folder-watch')).toContain('wird beobachtet');
    http.expectNone('/api/imports/batch');
  });

  it('sagt, wenn der Browser keine Ordner öffnen kann', async () => {
    const { fixture, store } = prepare(null);
    await store.start();
    await fixture.whenStable();
    expect(text(fixture, 'folder-unsupported')).toContain('Chrome oder Edge');
  });
});
