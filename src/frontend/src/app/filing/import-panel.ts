import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { KsApi, errorMessage } from '../api/ks-api';
import { ImportRun } from '../api/models';

const SOURCES = [
  { value: '', label: 'Automatisch erkennen' },
  { value: 'traderepublic-csv', label: 'Trade Republic CSV' },
  { value: 'bitget-csv', label: 'Bitget CSV (Futures)' },
  { value: 'bitget-api', label: 'Bitget API-Bündel (JSON)' },
  { value: 'bitvavo-csv', label: 'Bitvavo CSV' },
  { value: 'generic-csv', label: 'Allgemeines CSV' },
];

/** Import einer Datei in ein bestimmtes Konto: Datei wählen, prüfen, übernehmen oder verwerfen. */
@Component({
  selector: 'ks-import-panel',
  imports: [FormsModule, MatButtonModule, MatExpansionModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatSelectModule],
  template: `
    <label
      class="drop"
      [class.over]="dragOver()"
      [class.has-file]="!!file()"
      (dragover)="$event.preventDefault(); dragOver.set(true)"
      (dragleave)="dragOver.set(false)"
      (drop)="drop($event)"
    >
      <input type="file" data-testid="file" (change)="pick($event)" accept=".csv,.json,.txt" hidden />
      <mat-icon>{{ file() ? 'description' : 'upload_file' }}</mat-icon>
      @if (file(); as f) {
        <strong data-testid="file-name">{{ f.name }}</strong>
        <span class="muted" i18n="@@imp.otherFile">Klicken, um eine andere Datei zu wählen</span>
      } @else {
        <strong i18n="@@imp.dropHere">Export-Datei von {{ accountName() }} hierher ziehen</strong>
        <span class="muted" i18n="@@imp.orClick">oder klicken zum Auswählen</span>
      }
    </label>

    <mat-expansion-panel class="advanced">
      <mat-expansion-panel-header>
        <mat-panel-title i18n="@@imp.advanced">Erweitert: Dateityp und Zeitzone</mat-panel-title>
      </mat-expansion-panel-header>
      <div class="row">
        <mat-form-field subscriptSizing="dynamic">
          <mat-label i18n="@@imp.source">Dateityp</mat-label>
          <mat-select [value]="source()" (valueChange)="source.set($event)">
            @for (s of sources; track s.value) {
              <mat-option [value]="s.value">{{ s.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field subscriptSizing="dynamic">
          <mat-label i18n="@@imp.tz">Zeitzone der Datei, z. B. UTC+2</mat-label>
          <input matInput [ngModel]="timeZone()" (ngModelChange)="timeZone.set($event)" name="tz" />
        </mat-form-field>
      </div>
      <p class="muted" i18n="@@imp.advancedHint">Nur nötig, wenn die automatische Erkennung danebenliegt.</p>
    </mat-expansion-panel>

    @if (!run()) {
      <div class="actions">
        <button matButton="filled" type="button" [disabled]="busy() || !file()" (click)="preview()" data-testid="preview">
          <mat-icon>visibility</mat-icon> <ng-container i18n="@@imp.check">Datei prüfen</ng-container>
        </button>
      </div>
    }
    @if (busy()) {
      <mat-progress-bar mode="indeterminate" />
    }
    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="import-error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (run(); as r) {
      <div class="result" data-testid="report">
        <div class="stats">
          <div><strong>{{ r.report.rowsRead }}</strong><span i18n="@@imp.rows">Zeilen</span></div>
          <div class="good"><strong>{{ r.report.new }}</strong><span i18n="@@imp.new">neu</span></div>
          <div><strong>{{ r.report.duplicates }}</strong><span i18n="@@imp.dups">schon vorhanden</span></div>
          <div [class.warn]="r.report.needsReview > 0"><strong>{{ r.report.needsReview }}</strong><span i18n="@@imp.review">zur Prüfung</span></div>
          <div [class.bad]="r.report.errors.length > 0"><strong>{{ r.report.errors.length }}</strong><span i18n="@@imp.errors">Fehler</span></div>
        </div>
        @for (w of r.report.warnings; track w) {
          <div class="banner info"><mat-icon>info</mat-icon><span class="grow">{{ w }}</span></div>
        }
        @if (r.report.errors.length > 0) {
          <mat-expansion-panel>
            <mat-expansion-panel-header><mat-panel-title i18n="@@imp.errorList">Fehlerhafte Zeilen anzeigen</mat-panel-title></mat-expansion-panel-header>
            <ul>
              @for (e of r.report.errors; track $index) {
                <li>Zeile {{ e.lineNumber ?? '–' }}: {{ e.reason }}</li>
              }
            </ul>
          </mat-expansion-panel>
        }
        @if (r.status === 'Committed') {
          <div class="banner ok" data-testid="committed"><mat-icon>check_circle</mat-icon>
            <span class="grow">{{ r.report.new }} <ng-container i18n="@@imp.committed">Buchungen übernommen.</ng-container></span>
            <button matButton type="button" (click)="reset()" i18n="@@imp.another">Weitere Datei</button>
          </div>
        } @else {
          <div class="actions">
            <button matButton="filled" type="button" [disabled]="busy()" (click)="commit(r)" data-testid="commit">
              <mat-icon>done</mat-icon> <ng-container i18n="@@imp.commit">Übernehmen</ng-container>
            </button>
            <button matButton type="button" [disabled]="busy()" (click)="discard(r)" data-testid="discard" i18n="@@imp.discard">Verwerfen</button>
          </div>
        }
      </div>
    }
  `,
  styles: `
    :host { display: block; }
    .drop {
      display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 24px 16px;
      border: 2px dashed var(--mat-sys-outline-variant); border-radius: 16px; cursor: pointer; text-align: center;
    }
    .drop mat-icon { font-size: 36px; width: 36px; height: 36px; color: var(--mat-sys-primary); }
    .drop.over, .drop:hover { border-color: var(--mat-sys-primary); background: var(--mat-sys-surface-container-high); }
    .drop.has-file { border-style: solid; border-color: var(--mat-sys-primary); }
    .advanced { margin-top: 12px; }
    .actions { display: flex; gap: 12px; margin: 12px 0; align-items: center; }
    .result { margin-top: 12px; }
    .stats { display: grid; grid-template-columns: repeat(auto-fit, minmax(100px, 1fr)); gap: 8px; margin-bottom: 12px; }
    .stats div { display: flex; flex-direction: column; padding: 10px 12px; border-radius: 12px; background: var(--mat-sys-surface-container-high); }
    .stats strong { font: var(--mat-sys-title-large); }
    .stats span { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .stats .good strong { color: var(--mat-sys-primary); }
    .stats .warn strong { color: #f9a825; }
    .stats .bad strong { color: var(--mat-sys-error); }
  `,
})
export class ImportPanel {
  private readonly api = inject(KsApi);

  readonly accountId = input.required<string>();
  readonly accountName = input('');
  /** Nach dem Übernehmen oder Verwerfen, damit die Strecke ihre Kennzahlen aktualisiert. */
  readonly changed = output<void>();

  protected readonly sources = SOURCES;
  protected readonly source = signal('');
  protected readonly timeZone = signal('');
  protected readonly file = signal<File | null>(null);
  protected readonly dragOver = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly run = signal<ImportRun | null>(null);

  protected pick(event: Event): void {
    this.setFile((event.target as HTMLInputElement).files?.[0] ?? null);
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
    this.setFile(event.dataTransfer?.files?.[0] ?? null);
  }

  private setFile(file: File | null): void {
    this.file.set(file);
    this.run.set(null);
    this.error.set(null);
  }

  protected reset(): void {
    this.setFile(null);
  }

  protected preview(): void {
    const file = this.file();
    if (!file) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.previewImport(file, this.accountId(), this.source() || null, this.timeZone().trim() || null).subscribe({
      next: (run) => {
        this.run.set(run);
        this.busy.set(false);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected commit(run: ImportRun): void {
    this.busy.set(true);
    this.api.commitImport(run.id).subscribe({
      next: (done) => {
        this.run.set(done);
        this.file.set(null);
        this.busy.set(false);
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected discard(run: ImportRun): void {
    this.api.discardImport(run.id).subscribe({
      next: () => {
        this.setFile(null);
        this.changed.emit();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
