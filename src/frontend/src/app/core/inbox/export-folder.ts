import { DOCUMENT, Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, from } from 'rxjs';
import { KsApi, UploadFile, errorMessage } from '../api/ks-api';
import { BatchFileResult } from '../api/models';
import { poll } from '../live/poll';
import { ConnectionStore } from '../stores/connection-store';
import { FolderMemory, FolderState } from './folder-memory';

/** Zugriff auf Ordner gibt es in Chrome und Edge; TypeScript kennt ihn noch nicht. */
interface FolderAccess {
  showDirectoryPicker?: (options: { id: string; mode: 'read' }) => Promise<FileSystemDirectoryHandle>;
}
type Permission = (options: { mode: 'read' }) => Promise<PermissionState>;
type Guarded = FileSystemDirectoryHandle & { queryPermission?: Permission; requestPermission?: Permission };

/** `ask`: Nach einem Neustart verlangt der Browser je nach Einstellung einen Klick, bevor er den Ordner wieder öffnet. */
export type FolderMode = 'unsupported' | 'off' | 'ask' | 'on';

export const CHECK_MS = 30_000;
const MAX_BYTES = 100 * 1024 * 1024;
/** ZIP-Dateien aus einem Ordner wie „Downloads“ können alles sein; gelesen werden nur solche, die nach einem Export heißen. */
const ZIP = /(bitget|trade.?republic|bitvavo|bybit|scalable|export|transa).*\.zip$/i;

const wanted = (f: File) => !f.name.startsWith('.') && f.size > 0 && f.size <= MAX_BYTES && (/\.csv$/i.test(f.name) || ZIP.test(f.name));
const keyOf = (f: File) => `${f.name}|${f.size}|${f.lastModified}`;

/**
 * Liest neue Exporte aus einem Ordner von selbst ein, solange die App offen ist, z. B. aus einem Ordner, den das Handy mit dem Rechner abgleicht.
 * Übernommen wird nur, was ohne Rückfrage lesbar ist; alles andere nennt `open` und bleibt für den Upload von Hand.
 */
@Injectable({ providedIn: 'root' })
export class ExportFolder {
  private readonly api = inject(KsApi);
  private readonly memory = inject(FolderMemory);
  private readonly connections = inject(ConnectionStore);
  private readonly picker = (inject(DOCUMENT).defaultView as FolderAccess | null)?.showDirectoryPicker;
  private readonly state = signal<FolderState | null>(null);
  private readonly granted = signal(false);
  private running = Promise.resolve();

  readonly mode = computed<FolderMode>(() => (!this.picker ? 'unsupported' : !this.state() ? 'off' : this.granted() ? 'on' : 'ask'));
  readonly name = computed(() => this.state()?.handle.name ?? '');
  readonly checkedAt = signal<Date | null>(null);
  /** Zuletzt von selbst übernommene Buchungen. */
  readonly added = signal<{ bookings: number; files: string[] } | null>(null);
  /** Dateien, die die App nicht ohne Rückfrage übernehmen konnte. */
  readonly open = signal<string[]>([]);
  readonly error = signal<string | null>(null);

  constructor() {
    poll(CHECK_MS, () => (this.mode() === 'on' ? from(this.scan()) : null), () => undefined);
  }

  /** Beim Start der App: den gemerkten Ordner wieder öffnen, wenn der Browser das ohne Klick erlaubt. */
  async start(): Promise<void> {
    if (!this.picker) return;
    const state = await this.memory.load().catch(() => undefined);
    if (!state) return;
    this.state.set(state);
    this.granted.set((await (state.handle as Guarded).queryPermission?.({ mode: 'read' })) === 'granted');
    if (this.granted()) await this.scan();
  }

  async choose(): Promise<void> {
    let handle: FileSystemDirectoryHandle;
    try {
      handle = await this.picker!.call(window, { id: 'exporte', mode: 'read' });
    } catch {
      // Auswahl abgebrochen.
      return;
    }
    this.added.set(null);
    this.open.set([]);
    await this.keep({ handle, seen: [] });
    this.granted.set(true);
    await this.scan();
  }

  async allow(): Promise<void> {
    this.granted.set((await (this.state()!.handle as Guarded).requestPermission?.({ mode: 'read' })) === 'granted');
    if (this.granted()) await this.scan();
  }

  async forget(): Promise<void> {
    await this.memory.clear().catch(() => undefined);
    this.state.set(null);
    this.granted.set(false);
    this.added.set(null);
    this.open.set([]);
    this.error.set(null);
  }

  private async keep(state: FolderState): Promise<void> {
    this.state.set(state);
    await this.memory.save(state).catch(() => undefined);
  }

  /** Neue und geänderte Dateien einlesen. Dieselbe Datei wird nur einmal geprüft; doppelte Buchungen erkennt der Server ohnehin. */
  private scan(): Promise<void> {
    // Nie zwei Durchläufe zugleich, sonst ginge dieselbe Datei doppelt zum Server.
    return (this.running = this.running.then(() => this.read()));
  }

  private async read(): Promise<void> {
    const state = this.state();
    if (!state) return;
    try {
      const files: File[] = [];
      for await (const entry of state.handle.values()) if (entry.kind === 'file') files.push(await (entry as FileSystemFileHandle).getFile());
      const fresh = files.filter((f) => wanted(f) && !state.seen.includes(keyOf(f)));
      if (fresh.length > 0) await this.take(fresh.map((file) => ({ file, path: file.name })));
      // Der Ordner kann inzwischen gewechselt sein; dann gilt der neue.
      if (this.state() !== state) return;
      if (fresh.length > 0) await this.keep({ ...state, seen: files.map(keyOf) });
      this.checkedAt.set(new Date());
      this.error.set(null);
    } catch (e) {
      if (e instanceof DOMException && e.name === 'NotAllowedError') this.granted.set(false);
      else this.error.set(e instanceof DOMException ? 'Der Ordner ist gerade nicht lesbar. Gibt es ihn noch?' : errorMessage(e));
    }
  }

  private async take(files: UploadFile[]): Promise<void> {
    const results = await firstValueFrom(this.api.batchImport(files));
    const clean = (r: BatchFileResult) => !!r.run && r.run.report.errors.length === 0 && r.run.report.unknownTypes.length === 0;
    const unclear = results.filter((r) => !clean(r) && !r.skipped);
    for (const r of unclear) if (r.run) await firstValueFrom(this.api.discardImport(r.run.id)).catch(() => undefined);
    const ready = results.filter(clean);
    if (ready.length > 0) {
      const done = await firstValueFrom(this.api.commitBatch(ready.map((r) => r.run!.id)));
      const bookings = done.committed.reduce((sum, r) => sum + r.report.new, 0);
      if (bookings > 0) this.added.set({ bookings, files: done.committed.map((r) => r.fileName) });
    }
    if (unclear.length > 0) this.open.update((o) => [...new Set([...o, ...unclear.map((r) => r.fileName)])]);
    if (ready.length > 0) this.connections.arrived();
  }
}
