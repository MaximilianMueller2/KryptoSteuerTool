import { Component, DestroyRef, OnInit, computed, inject, input, output, linkedSignal, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Alert } from '../../alert/alert';
import { KsApi, UploadFile, errorMessage, relativePath } from '../../api/ks-api';
import { BatchFileResult } from '../../api/models';
import { droppedFiles } from '../dropped-files';
import { ImportResults } from './import-results/import-results';

const SOURCES = [
  { value: 'traderepublic-csv', label: 'Trade Republic' },
  { value: 'bitget-csv', label: 'Bitget (CSV)' },
  { value: 'bitget-api', label: 'Bitget (API-Datei)' },
  { value: 'bitvavo-csv', label: 'Bitvavo' },
  { value: 'bybit-csv', label: 'Bybit' },
  { value: 'coinbase-csv', label: 'Coinbase' },
  { value: 'kraken-csv', label: 'Kraken' },
  { value: 'scalable-csv', label: 'Scalable Capital' },
  { value: 'generic-csv', label: 'Allgemeines CSV' },
];

/**
 * Exporte hochladen: mehrere Dateien, ein ZIP oder ein ganzer Ordner auf einmal. Jede Datei wird erkannt und dem Konto ihres Brokers
 * zugeordnet (fehlt es, legt die App es an); schon vorhandene Buchungen werden übersprungen, nur neue angehängt.
 */
@Component({
  selector: 'ks-batch-import',
  imports: [RouterLink, Alert, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatSelectModule, ImportResults],
  templateUrl: './batch-import.html',
  styleUrl: './batch-import.scss',
})
export class BatchImport implements OnInit {
  private readonly api = inject(KsApi);

  readonly accounts = input<{ id: string; name: string }[]>([]);
  /** Schon ausgewählte Dateien, z. B. irgendwo in der App abgelegt; sie werden sofort geprüft. */
  readonly initial = input<UploadFile[]>([]);
  /** Verweis auf die Hilfe; im Fenster zum Konto stand der Weg zur Datei schon einen Schritt vorher. */
  readonly guide = input(true);
  /** Festes Konto für alle Dateien; leer heißt, die App ordnet selbst zu. */
  readonly into = input('');
  /** Nach dem Übernehmen oder wenn beim Prüfen Konten neu angelegt wurden. */
  readonly changed = output<void>();

  protected readonly files = signal<UploadFile[]>([]);
  /** Nur nötig, wenn die Erkennung danebenliegt; leer bedeutet automatisch. */
  protected readonly target = linkedSignal(() => this.into());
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

  protected readonly problems = computed(() => this.results().some((r) => !r.run && r.error));

  private left = false;
  private saving = false;

  constructor() {
    // Wer weggeht, ohne zu übernehmen, lässt keine Vorschau auf dem Server zurück.
    inject(DestroyRef).onDestroy(() => {
      this.left = true;
      if (!this.committed() && !this.saving) this.discard(this.runIds());
    });
  }

  ngOnInit(): void {
    if (this.initial().length > 0) this.setFiles(this.initial());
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
    this.setFiles(await droppedFiles(event.dataTransfer));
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
    if (!this.committed()) this.discard(this.runIds());
    this.results.set([]);
    this.committed.set(false);
    this.error.set(null);
  }

  private discard(ids: string[]): void {
    ids.forEach((id) => this.api.discardImport(id).subscribe({ error: () => undefined }));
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
        if (this.left) return this.discard(results.flatMap((r) => r.run?.id ?? []));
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
    this.saving = true;
    this.api.commitBatch(this.runIds()).subscribe({
      next: (result) => {
        this.saving = false;
        this.committedNew.set(result.committed.reduce((sum, r) => sum + r.report.new, 0));
        this.unchanged.set(result.unchanged.length);
        this.committed.set(true);
        this.files.set([]);
        this.busy.set(false);
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.saving = false;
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
