import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { KsApi, UploadFile, errorMessage, relativePath } from '../api/ks-api';
import { BatchFileResult } from '../api/models';

const SOURCES = [
  { value: 'traderepublic-csv', label: 'Trade Republic' },
  { value: 'bitget-csv', label: 'Bitget (CSV)' },
  { value: 'bitget-api', label: 'Bitget (API-Datei)' },
  { value: 'bitvavo-csv', label: 'Bitvavo' },
  { value: 'scalable-csv', label: 'Scalable Capital' },
  { value: 'generic-csv', label: 'Allgemeines CSV' },
];

/** Liest einen abgelegten Ordner rekursiv (Drag & Drop); Dateien behalten ihren Pfad im Ordner. */
async function readEntry(entry: FileSystemEntry, prefix = ''): Promise<UploadFile[]> {
  if (entry.isFile) {
    const file = await new Promise<File>((resolve, reject) => (entry as FileSystemFileEntry).file(resolve, reject));
    return [{ file, path: prefix + file.name }];
  }
  const reader = (entry as FileSystemDirectoryEntry).createReader();
  const children: FileSystemEntry[] = [];
  // readEntries liefert in Blöcken; so lange lesen, bis nichts mehr kommt.
  for (;;) {
    const batch = await new Promise<FileSystemEntry[]>((resolve, reject) => reader.readEntries(resolve, reject));
    if (batch.length === 0) break;
    children.push(...batch);
  }
  const nested = await Promise.all(children.map((c) => readEntry(c, `${prefix}${entry.name}/`)));
  return nested.flat();
}

/**
 * Exporte hochladen: mehrere Dateien, ein ZIP oder ein ganzer Ordner auf einmal. Jede Datei wird erkannt und dem Konto ihres Brokers
 * zugeordnet (fehlt es, legt die App es an); schon vorhandene Buchungen werden übersprungen, nur neue angehängt.
 */
@Component({
  selector: 'ks-batch-import',
  imports: [MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatSelectModule],
  template: `
    @if (results().length === 0) {
      <div
        class="drop"
        role="group"
        aria-label="Dateien hochladen"
        i18n-aria-label="@@batch.region"
        [class.over]="dragOver()"
        (dragover)="$event.preventDefault(); dragOver.set(true)"
        (dragleave)="dragOver.set(false)"
        (drop)="drop($event)"
        data-testid="batch-drop"
      >
        <mat-icon>cloud_upload</mat-icon>
        @if (busy()) {
          <strong data-testid="batch-selected">{{ files().length }} {{ files().length === 1 ? 'Datei wird' : 'Dateien werden' }} geprüft …</strong>
        } @else {
          <strong i18n="@@batch.drop">Exporte hierher ziehen</strong>
          <span class="muted" i18n="@@batch.dropHint">ZIP, CSV-Dateien oder ein ganzer Ordner. Doppelte Buchungen erkennt die App.</span>
          <div class="actions">
            <button matButton="filled" type="button" (click)="picker.click()" data-testid="batch-pick" i18n="@@batch.pick">ZIP oder Dateien wählen</button>
            <button matButton type="button" (click)="folder.click()" i18n="@@batch.folder">Ordner wählen</button>
          </div>
        }
      </div>
    }
    <input #picker type="file" multiple accept=".csv,.json,.txt,.zip" hidden (change)="pick($event)" data-testid="batch-files" />
    <input #folder type="file" hidden webkitdirectory multiple (change)="pick($event)" data-testid="batch-folder" />

    @if (busy()) { <mat-progress-bar mode="indeterminate" /> }
    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="batch-error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (results().length > 0) {
      @if (imports().length > 0) {
        <ul class="files" data-testid="batch-results">
          @for (r of imports(); track r.fileName) {
            <li [attr.data-file]="r.fileName">
              <div class="line">
                <span class="name" [title]="r.fileName">{{ shortName(r.fileName) }}</span>
                <span class="count" [class.good]="r.run!.report.new > 0" [class.muted]="r.run!.report.new === 0">{{ newText(r) }}</span>
              </div>
              <div class="muted small">
                {{ detailText(r) }}
                @if (r.accountCreated) { <span class="chip new" i18n="@@batch.created">neu angelegt</span> }
              </div>
              @for (e of r.run!.report.errors.slice(0, 3); track $index) {
                <p class="note bad" data-testid="batch-row-error"><mat-icon class="inline">error</mat-icon> {{ e.lineNumber ? 'Zeile ' + e.lineNumber + ': ' : '' }}{{ e.reason }}</p>
              }
              @if (r.run!.report.errors.length > 3) { <p class="note bad">und {{ r.run!.report.errors.length - 3 }} weitere Fehler</p> }
              @for (w of r.run!.report.warnings; track $index) {
                <p class="note muted" data-testid="batch-warning"><mat-icon class="inline">info</mat-icon> {{ w }}</p>
              }
            </li>
          }
        </ul>
      }

      @if (problems().length > 0) {
        <h4 i18n="@@batch.problems">Nicht importiert, bitte ansehen</h4>
        <ul class="files" data-testid="batch-problems">
          @for (r of problems(); track r.fileName) {
            <li [attr.data-file]="r.fileName">
              <span class="name" [title]="r.fileName">{{ shortName(r.fileName) }}</span>
              <p class="note bad" data-testid="batch-reason"><mat-icon class="inline">error</mat-icon> {{ r.error }}</p>
            </li>
          }
        </ul>
      }

      @if (skipped().length > 0) {
        <details class="skipped" data-testid="batch-skipped">
          <summary>{{ skippedText() }}</summary>
          @for (g of skipped(); track g.reason) {
            <p class="reason">{{ g.reason }} ({{ g.names.length }})</p>
            <ul class="names-list">
              @for (n of g.names; track $index) { <li>{{ n }}</li> }
            </ul>
          }
        </details>
      }

      @if (!committed() && !busy()) {
        <details class="more" [open]="problems().length > 0" data-testid="batch-options">
          <summary i18n="@@batch.options">Falsch erkannt? Konto oder Dateityp selbst festlegen</summary>
          <div class="actions">
            <mat-form-field subscriptSizing="dynamic">
              <mat-label i18n="@@batch.target">Konto</mat-label>
              <mat-select [value]="target()" (valueChange)="target.set($event)" data-testid="batch-target">
                <mat-option value="" i18n="@@batch.auto">Automatisch</mat-option>
                @for (a of accounts(); track a.id) { <mat-option [value]="a.id">{{ a.name }}</mat-option> }
              </mat-select>
            </mat-form-field>
            <mat-form-field subscriptSizing="dynamic">
              <mat-label i18n="@@batch.source">Dateityp</mat-label>
              <mat-select [value]="source()" (valueChange)="source.set($event)" data-testid="batch-source">
                <mat-option value="" i18n="@@batch.auto2">Automatisch</mat-option>
                @for (s of sources; track s.value) { <mat-option [value]="s.value">{{ s.label }}</mat-option> }
              </mat-select>
            </mat-form-field>
            <mat-form-field subscriptSizing="dynamic">
              <mat-label i18n="@@batch.tz">Zeitzone, z. B. UTC+2</mat-label>
              <input matInput #tz [value]="timeZone()" (change)="timeZone.set(tz.value.trim())" data-testid="batch-timezone" />
            </mat-form-field>
            <button matButton="outlined" type="button" (click)="again()" data-testid="batch-again" i18n="@@batch.again">Neu prüfen</button>
          </div>
        </details>
      }

      @if (committed()) {
        <div class="banner ok done" data-testid="batch-done"><mat-icon>check_circle</mat-icon>
          <span class="grow">{{ doneText() }}</span>
          <button matButton type="button" (click)="reset()" i18n="@@batch.more">Weitere Dateien</button>
        </div>
      } @else if (imports().length === 0) {
        <div class="actions"><button matButton type="button" (click)="reset()" i18n="@@batch.other">Andere Dateien wählen</button></div>
      } @else {
        <div class="actions">
          <button matButton="filled" type="button" [disabled]="busy() || runIds().length === 0" (click)="commit()" data-testid="batch-commit">
            <mat-icon>done_all</mat-icon> <ng-container i18n="@@batch.commit">Übernehmen</ng-container>
          </button>
          <button matButton type="button" [disabled]="busy()" (click)="reset()" data-testid="batch-discard" i18n="@@batch.discard">Abbrechen</button>
        </div>
      }
    }
  `,
  styles: `
    :host { display: block; }
    .drop {
      display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 24px 16px; text-align: center;
      border: 2px dashed var(--mat-sys-outline-variant); border-radius: 16px;
    }
    .drop mat-icon { font-size: 36px; width: 36px; height: 36px; color: var(--mat-sys-primary); }
    .drop.over { border-color: var(--mat-sys-primary); background: var(--mat-sys-surface-container-high); }
    .actions { display: flex; flex-wrap: wrap; gap: 12px; align-items: center; margin: 12px 0; }
    .drop .actions { justify-content: center; margin-bottom: 0; }
    .more { margin: 12px 0; }
    .files { list-style: none; margin: 12px 0; padding: 0; }
    .files > li { padding: 10px 0; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .line { display: flex; flex-wrap: wrap; gap: 4px 16px; justify-content: space-between; }
    .name { overflow-wrap: anywhere; min-width: 0; font-weight: 500; }
    .count { font-variant-numeric: tabular-nums; }
    .small { font: var(--mat-sys-body-small); }
    .note { margin: 6px 0 0; font: var(--mat-sys-body-small); overflow-wrap: anywhere; }
    h4 { margin: 16px 0 0; }
    .skipped { margin: 12px 0; }
    .skipped summary { cursor: pointer; color: var(--mat-sys-on-surface-variant); }
    .reason { margin: 12px 0 4px; }
    .names-list { margin: 0; padding-left: 20px; font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); overflow-wrap: anywhere; }
    .good { color: var(--mat-sys-primary); font-weight: 500; }
    .bad { color: var(--mat-sys-error); }
    mat-icon.inline { font-size: 16px; width: 16px; height: 16px; vertical-align: -3px; }
    .done { flex-wrap: wrap; }
    .done .grow { flex: 1 1 220px; }
    .chip.new { margin-left: 6px; padding: 2px 8px; }
  `,
})
export class BatchImport {
  private readonly api = inject(KsApi);

  readonly accounts = input<{ id: string; name: string }[]>([]);
  /** Nach dem Übernehmen oder wenn beim Prüfen Konten neu angelegt wurden. */
  readonly changed = output<void>();

  protected readonly files = signal<UploadFile[]>([]);
  /** Nur nötig, wenn die Erkennung danebenliegt; leer bedeutet automatisch. */
  protected readonly target = signal('');
  protected readonly source = signal('');
  protected readonly timeZone = signal('');
  protected readonly sources = SOURCES;
  protected readonly dragOver = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly results = signal<BatchFileResult[]>([]);
  protected readonly committed = signal(false);
  /** Geprüfte Dateien warten noch auf „Übernehmen“. */
  readonly waiting = computed(() => this.runIds().length > 0 && !this.committed());
  protected readonly committedNew = signal(0);
  protected readonly unchanged = signal(0);

  protected readonly doneText = computed(() => {
    const fresh = this.committedNew();
    const unchanged = this.unchanged();
    const head = fresh > 0
      ? `${fresh.toLocaleString('de-DE')} neue Buchungen übernommen.`
      : 'Alles schon da: Die Dateien enthielten keine neuen Buchungen.';
    if (unchanged === 0 || fresh === 0) return head;
    return unchanged === 1
      ? `${head} 1 Datei enthielt nichts Neues und wurde nicht gespeichert.`
      : `${head} ${unchanged} Dateien enthielten nichts Neues und wurden nicht gespeichert.`;
  });

  protected readonly runIds = computed(() => this.results().filter((r) => r.run).map((r) => r.run!.id));

  /** Dateien mit Vorschau, solche mit neuen Buchungen zuerst. */
  protected readonly imports = computed(() =>
    this.results().filter((r) => r.run).sort((a, b) => Math.sign(b.run!.report.new) - Math.sign(a.run!.report.new)));
  protected readonly problems = computed(() => this.results().filter((r) => !r.run && r.error));
  /** Bewusst übersprungene Dateien (leer, doppelt, nur Übersicht), nach Grund zusammengefasst. */
  protected readonly skipped = computed(() => {
    const groups = new Map<string, string[]>();
    for (const r of this.results()) {
      if (r.run || r.error || !r.skipped) continue;
      groups.set(r.skipped, [...(groups.get(r.skipped) ?? []), this.shortName(r.fileName)]);
    }
    return [...groups].map(([reason, names]) => ({ reason, names }));
  });
  protected readonly skippedText = computed(() => {
    const count = this.skipped().reduce((sum, g) => sum + g.names.length, 0);
    return count === 1
      ? '1 weitere Datei wird nicht gebraucht (leer, doppelt oder nur eine Übersicht)'
      : `${count} weitere Dateien werden nicht gebraucht (leer, doppelt oder nur eine Übersicht)`;
  });

  /** Dateiname ohne Pfad und ohne den Anhang aus Kundennummer und Zeitstempel, den Bitget ergänzt; der volle Pfad steht im Tooltip. */
  protected shortName(path: string): string {
    const name = path.split('/').pop() || path;
    return name.replace(/[ _]\d{6,}-\d{4}-\d{2}-\d{2}[ _][\d:._]+(?=\.csv$)/i, '');
  }

  protected newText(r: BatchFileResult): string {
    const fresh = r.run!.report.new;
    if (fresh === 0) return r.run!.report.errors.length > 0 ? 'nicht lesbar' : 'nichts Neues';
    return `${fresh.toLocaleString('de-DE')} neue ${fresh === 1 ? 'Buchung' : 'Buchungen'}`;
  }

  protected detailText(r: BatchFileResult): string {
    const { periodFromUtc: from, periodToUtc: to, duplicates, needsReview } = r.run!.report;
    const day = (iso: string) => new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Europe/Berlin' });
    return [
      r.account,
      from && to ? `${day(from)} – ${day(to)}` : null,
      duplicates > 0 ? `${duplicates.toLocaleString('de-DE')} schon vorhanden` : null,
      needsReview > 0 ? `${needsReview.toLocaleString('de-DE')} zu prüfen` : null,
    ].filter(Boolean).join(' · ');
  }

  protected pick(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.setFiles(Array.from(input.files ?? []).map((file) => ({ file, path: relativePath(file) })));
    input.value = '';
  }

  protected async drop(event: DragEvent): Promise<void> {
    event.preventDefault();
    this.dragOver.set(false);
    if (this.busy()) return;
    const items = Array.from(event.dataTransfer?.items ?? []);
    const entries = items.map((i) => i.webkitGetAsEntry?.()).filter((e): e is FileSystemEntry => !!e);
    if (entries.length > 0) {
      try {
        this.setFiles((await Promise.all(entries.map((e) => readEntry(e)))).flat());
        return;
      } catch {
        // Fällt auf die einfache Dateiliste zurück.
      }
    }
    this.setFiles(Array.from(event.dataTransfer?.files ?? []).map((file) => ({ file, path: file.name })));
  }

  /** Neue Auswahl: sofort prüfen. Gespeichert wird erst beim Übernehmen. */
  private setFiles(files: UploadFile[]): void {
    this.clear();
    // Versteckte Systemdateien (z. B. .DS_Store) gar nicht erst hochladen.
    this.files.set(files.filter((f) => !f.file.name.startsWith('.')));
    this.preview();
  }

  /** Ergebnis verwerfen; noch nicht übernommene Vorschauen werden auf dem Server gelöscht. */
  private clear(): void {
    if (!this.committed()) this.runIds().forEach((id) => this.api.discardImport(id).subscribe({ error: () => undefined }));
    this.results.set([]);
    this.committed.set(false);
    this.error.set(null);
  }

  /** Dieselben Dateien noch einmal prüfen, jetzt mit selbst gewähltem Konto, Dateityp oder Zeitzone. */
  protected again(): void {
    this.clear();
    this.preview();
  }

  private preview(): void {
    if (this.files().length === 0) return;
    this.busy.set(true);
    this.api.batchImport(this.files(), { accountId: this.target(), source: this.source(), timeZone: this.timeZone() }).subscribe({
      next: (results) => {
        this.results.set(results);
        this.busy.set(false);
        // Neu angelegte Konten sofort in der Liste zeigen.
        if (results.some((r) => r.accountCreated)) this.changed.emit();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected commit(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.commitBatch(this.runIds()).subscribe({
      next: (result) => {
        this.committedNew.set(result.committed.reduce((sum, r) => sum + r.report.new, 0));
        this.unchanged.set(result.unchanged.length);
        this.committed.set(true);
        this.files.set([]);
        this.busy.set(false);
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected reset(): void {
    this.clear();
    this.files.set([]);
    this.target.set('');
    this.source.set('');
    this.timeZone.set('');
  }
}
