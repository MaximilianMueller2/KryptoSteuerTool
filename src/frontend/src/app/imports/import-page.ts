import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { Account, AccountType, ImportRun } from '../api/models';

const SOURCES = [
  { value: '', label: 'Automatisch erkennen' },
  { value: 'traderepublic-csv', label: 'Trade Republic CSV' },
  { value: 'bitget-csv', label: 'Bitget CSV (Futures)' },
  { value: 'bitget-api', label: 'Bitget API-Bündel (JSON)' },
  { value: 'generic-csv', label: 'Allgemeines CSV' },
];

const SOURCE_LABELS: Record<string, string> = {
  'traderepublic-csv': 'Trade Republic',
  'bitget-csv': 'Bitget Futures',
  'bitget-api': 'Bitget API',
  'generic-csv': 'Allgemeines CSV',
};

const PRESETS: { label: string; name: string; type: AccountType; platform: string; country: string }[] = [
  { label: 'Trade Republic', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE' },
  { label: 'Bitget', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC' },
];

@Component({
  selector: 'ks-import-page',
  imports: [
    DatePipe, FormsModule, RouterLink, MatButtonModule, MatExpansionModule, MatFormFieldModule, MatIconModule, MatInputModule,
    MatProgressBarModule, MatSelectModule,
  ],
  template: `
    <div class="page-head">
      <div class="step-no" i18n="@@import.step">Schritt 1</div>
      <h1 i18n="@@import.title">Daten importieren</h1>
      <p i18n="@@import.lead">
        Lade die Exporte deiner Börsen und Broker hoch. Du kannst dieselbe Datei gefahrlos mehrmals importieren: doppelte Buchungen werden erkannt.
      </p>
    </div>

    <div class="layout">
      <div>
        <section class="panel">
          <h2><span class="letter">a</span> <ng-container i18n="@@import.whichAccount">Von welchem Konto stammt die Datei?</ng-container></h2>
          <div class="choices" data-testid="accounts">
            @for (a of accounts(); track a.id) {
              <button type="button" class="choice" [class.selected]="a.id === accountId()" (click)="accountId.set(a.id)" [attr.aria-pressed]="a.id === accountId()">
                <mat-icon>{{ a.type === 'Exchange' ? 'currency_bitcoin' : a.type === 'Wallet' ? 'wallet' : 'account_balance' }}</mat-icon>
                <span>{{ a.name }}</span>
              </button>
            }
            @for (p of missingPresets(); track p.platform) {
              <button type="button" class="choice add" (click)="createPreset(p)" [attr.data-testid]="'preset-' + p.platform">
                <mat-icon>add</mat-icon>
                <span>{{ p.label }}</span>
              </button>
            }
          </div>
          @if (accounts().length === 0) {
            <p class="muted" data-testid="no-accounts" i18n="@@import.noAccounts">Lege zuerst das Konto an, indem du oben auf die Plattform klickst.</p>
          }
        </section>

        <section class="panel">
          <h2><span class="letter">b</span> <ng-container i18n="@@import.whichFile">Datei auswählen</ng-container></h2>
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
              <span class="muted" i18n="@@import.otherFile">Klicken, um eine andere Datei zu wählen</span>
            } @else {
              <strong i18n="@@import.dropHere">CSV-Datei hierher ziehen</strong>
              <span class="muted" i18n="@@import.orClick">oder klicken zum Auswählen</span>
            }
          </label>

          <mat-expansion-panel class="advanced">
            <mat-expansion-panel-header>
              <mat-panel-title i18n="@@import.advanced">Erweitert: Dateityp und Zeitzone</mat-panel-title>
            </mat-expansion-panel-header>
            <div class="row">
              <mat-form-field>
                <mat-label i18n="@@import.source">Dateityp</mat-label>
                <mat-select [value]="source()" (valueChange)="source.set($event)">
                  @for (s of sources; track s.value) {
                    <mat-option [value]="s.value">{{ s.label }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
              <mat-form-field>
                <mat-label i18n="@@import.tz">Zeitzone der Datei, z. B. UTC+2</mat-label>
                <input matInput [ngModel]="timeZone()" (ngModelChange)="timeZone.set($event)" name="tz" />
              </mat-form-field>
            </div>
            <p class="muted" i18n="@@import.advancedHint">Nur nötig, wenn die automatische Erkennung danebenliegt.</p>
          </mat-expansion-panel>

          <div class="actions">
            <button matButton="filled" type="button" [disabled]="busy() || !file() || !accountId()" (click)="preview()" data-testid="preview">
              <mat-icon>visibility</mat-icon> <ng-container i18n="@@import.preview">Datei prüfen</ng-container>
            </button>
            @if (!accountId() && file()) {
              <span class="muted" i18n="@@import.chooseAccount">Bitte oben ein Konto wählen.</span>
            }
          </div>
          @if (busy()) {
            <mat-progress-bar mode="indeterminate" />
          }
        </section>

        @if (error(); as e) {
          <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
        }

        @if (run(); as r) {
          <section class="panel result" data-testid="report">
            @if (r.status === 'Committed') {
              <div class="banner ok" data-testid="committed">
                <mat-icon>check_circle</mat-icon>
                <span class="grow">
                  {{ r.report.new }} <ng-container i18n="@@import.committedText">Buchungen übernommen.</ng-container>
                </span>
                <a matButton="filled" routerLink="/" i18n="@@import.next">Weiter zur Übersicht</a>
              </div>
            } @else {
              <h2><span class="letter">c</span> <ng-container i18n="@@import.checkResult">Ergebnis prüfen und übernehmen</ng-container></h2>
              <p class="sub">
                <strong>{{ r.fileName }}</strong> · {{ sourceLabel(r.source) }}
              </p>
            }
            <div class="stats">
              <div><strong>{{ r.report.rowsRead }}</strong><span i18n="@@import.rows">Zeilen gelesen</span></div>
              <div class="good"><strong>{{ r.report.new }}</strong><span i18n="@@import.new">neue Buchungen</span></div>
              <div><strong>{{ r.report.duplicates }}</strong><span i18n="@@import.dups">schon vorhanden</span></div>
              <div [class.warn]="r.report.needsReview > 0"><strong>{{ r.report.needsReview }}</strong><span i18n="@@import.review">zur Prüfung</span></div>
              <div [class.bad]="r.report.errors.length > 0"><strong>{{ r.report.errors.length }}</strong><span i18n="@@import.errors">Fehler</span></div>
            </div>
            @for (w of r.report.warnings; track w) {
              <div class="banner info"><mat-icon>info</mat-icon><span class="grow">{{ w }}</span></div>
            }
            @if (r.report.errors.length > 0) {
              <mat-expansion-panel>
                <mat-expansion-panel-header><mat-panel-title i18n="@@import.errorList">Fehlerhafte Zeilen anzeigen</mat-panel-title></mat-expansion-panel-header>
                <ul>
                  @for (e of r.report.errors; track $index) {
                    <li>Zeile {{ e.lineNumber ?? '–' }}: {{ e.reason }}</li>
                  }
                </ul>
              </mat-expansion-panel>
            }
            @if (r.report.unknownTypes.length > 0) {
              <p class="muted small" i18n="@@import.unknown">
                Nicht automatisch auswertbar (landen in Schritt 3 „Prüfen“): {{ r.report.unknownTypes.join(', ') }}
              </p>
            }
            @if (r.status !== 'Committed') {
              <div class="actions">
                <button matButton="filled" type="button" [disabled]="busy()" (click)="commit(r)" data-testid="commit">
                  <mat-icon>done</mat-icon> <ng-container i18n="@@import.commit">Übernehmen</ng-container>
                </button>
                <button matButton type="button" [disabled]="busy()" (click)="discard(r)" data-testid="discard" i18n="@@import.discard">Verwerfen</button>
              </div>
            }
          </section>
        }

        @if (store.overview()?.imports?.length) {
          <section class="panel">
            <h2 i18n="@@import.history">Bisherige Importe</h2>
            <div class="table-wrap">
              <table class="data" data-testid="history">
                <thead>
                  <tr>
                    <th i18n="@@import.hDate">Datum</th><th i18n="@@import.hFile">Datei</th><th i18n="@@import.hAccount">Konto</th>
                    <th class="num" i18n="@@import.hNew">Neu</th><th i18n="@@import.hStatus">Status</th>
                  </tr>
                </thead>
                <tbody>
                  @for (i of store.overview()!.imports; track i.id) {
                    <tr>
                      <td>{{ i.createdAtUtc | date: 'dd.MM.yyyy HH:mm' }}</td>
                      <td>{{ i.fileName }}</td>
                      <td>{{ i.account }}</td>
                      <td class="num">{{ i.new ?? '–' }}</td>
                      <td>
                        @if (i.status === 'Committed') {
                          <span class="ok-text" i18n="@@import.sCommitted">übernommen</span>
                        } @else {
                          <span class="warn-text" i18n="@@import.sPending">nicht übernommen</span>
                          <button matButton type="button" (click)="discardById(i.id)" i18n="@@import.remove">Entfernen</button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </section>
        }
      </div>

      <aside class="panel help">
        <h2><mat-icon>help</mat-icon> <ng-container i18n="@@import.helpTitle">Wo bekomme ich die Datei?</ng-container></h2>
        <h3>Trade Republic</h3>
        <p i18n="@@import.helpTr">In der App oder im Webzugang den Transaktionsexport als CSV herunterladen. Er enthält Krypto, Wertpapiere, Zinsen und Steuern.</p>
        <h3>Bitget</h3>
        <p i18n="@@import.helpBitget">
          Den Transaktionsverlauf der USDT-M-Futures als CSV exportieren. Ist der Zeitraum je Export begrenzt, mehrere Dateien nacheinander importieren.
        </p>
        <p i18n="@@import.helpApi">
          Alternativ automatisch per API: <a routerLink="/konten">Konten → Bitget verbinden</a>.
        </p>
        <h3 i18n="@@import.helpOther">Andere Börsen</h3>
        <p i18n="@@import.helpGeneric">Über das allgemeine CSV-Format; die Spalten sind in der Anleitung (docs/04-importe.md) beschrieben.</p>
      </aside>
    </div>
  `,
  styles: `
    .layout {
      display: grid;
      grid-template-columns: minmax(0, 1fr) 300px;
      gap: 16px;
      align-items: start;
    }
    @media (max-width: 900px) {
      .layout {
        grid-template-columns: 1fr;
      }
    }
    .letter {
      display: inline-grid;
      place-items: center;
      width: 26px;
      height: 26px;
      border-radius: 50%;
      background: var(--mat-sys-primary);
      color: var(--mat-sys-on-primary);
      font: var(--mat-sys-label-large);
      margin-right: 4px;
    }
    h2 {
      display: flex;
      align-items: center;
      gap: 6px;
      margin-bottom: 16px !important;
    }
    .choices {
      display: flex;
      flex-wrap: wrap;
      gap: 12px;
    }
    .choice {
      display: flex;
      align-items: center;
      gap: 10px;
      min-width: 170px;
      padding: 14px 18px;
      border-radius: 12px;
      border: 1.5px solid var(--mat-sys-outline-variant);
      background: var(--mat-sys-surface-container-low);
      color: inherit;
      font: var(--mat-sys-title-small);
      cursor: pointer;
    }
    .choice:hover {
      border-color: var(--mat-sys-outline);
    }
    .choice.selected {
      border-color: var(--mat-sys-primary);
      background: var(--mat-sys-secondary-container);
      color: var(--mat-sys-on-secondary-container);
    }
    .choice.add {
      border-style: dashed;
      color: var(--mat-sys-on-surface-variant);
    }
    .drop {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 6px;
      padding: 36px 16px;
      border: 2px dashed var(--mat-sys-outline-variant);
      border-radius: 16px;
      cursor: pointer;
      text-align: center;
    }
    .drop mat-icon {
      font-size: 40px;
      width: 40px;
      height: 40px;
      color: var(--mat-sys-primary);
    }
    .drop.over,
    .drop:hover {
      border-color: var(--mat-sys-primary);
      background: var(--mat-sys-surface-container-high);
    }
    .drop.has-file {
      border-style: solid;
      border-color: var(--mat-sys-primary);
    }
    .advanced {
      margin-top: 16px;
    }
    .actions {
      display: flex;
      align-items: center;
      gap: 12px;
      margin-top: 16px;
    }
    .stats {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(120px, 1fr));
      gap: 12px;
      margin-bottom: 16px;
    }
    .stats div {
      display: flex;
      flex-direction: column;
      padding: 12px;
      border-radius: 12px;
      background: var(--mat-sys-surface-container-high);
    }
    .stats strong {
      font: var(--mat-sys-headline-small);
    }
    .stats span {
      color: var(--mat-sys-on-surface-variant);
    }
    .stats .good strong {
      color: var(--mat-sys-primary);
    }
    .stats .warn strong {
      color: var(--mat-sys-tertiary);
    }
    .stats .bad strong {
      color: var(--mat-sys-error);
    }
    .small {
      font: var(--mat-sys-body-small);
    }
    .help h2 mat-icon {
      color: var(--mat-sys-primary);
    }
    .help h3 {
      font: var(--mat-sys-title-small);
      margin: 16px 0 4px;
    }
    .help p {
      margin: 0 0 8px;
      color: var(--mat-sys-on-surface-variant);
      font: var(--mat-sys-body-medium);
    }
    .ok-text {
      color: #2e7d32;
    }
    .warn-text {
      color: var(--mat-sys-tertiary);
    }
  `,
})
export class ImportPage {
  private readonly api = inject(KsApi);
  protected readonly store = inject(OverviewStore);

  protected readonly sources = SOURCES;
  protected readonly accounts = signal<Account[]>([]);
  protected readonly missingPresets = computed(() =>
    PRESETS.filter((p) => !this.accounts().some((a) => a.platform.toLowerCase() === p.platform.toLowerCase())),
  );
  protected readonly accountId = signal('');
  protected readonly source = signal('');
  protected readonly timeZone = signal('');
  protected readonly file = signal<File | null>(null);
  protected readonly dragOver = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly run = signal<ImportRun | null>(null);

  constructor() {
    this.loadAccounts();
    this.store.refresh();
  }

  protected sourceLabel(source: string): string {
    return SOURCE_LABELS[source] ?? source;
  }

  private loadAccounts(selectPlatform?: string): void {
    this.api.listAccounts().subscribe({
      next: (accounts) => {
        this.accounts.set(accounts);
        const preferred = selectPlatform ? accounts.find((a) => a.platform === selectPlatform) : undefined;
        if (preferred) this.accountId.set(preferred.id);
        else if (!this.accountId() && accounts.length === 1) this.accountId.set(accounts[0].id);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected createPreset(p: (typeof PRESETS)[number]): void {
    this.api.createAccount({ name: p.name, type: p.type, platform: p.platform, country: p.country }).subscribe({
      next: () => this.loadAccounts(p.platform),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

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
    // Kontovorschlag aus dem Dateinamen, wenn noch keins gewählt ist.
    if (file && !this.accountId()) {
      const name = file.name.toLowerCase();
      const platform = name.includes('futures') || name.includes('bitget') ? 'bitget' : name.includes('republic') || name.includes('transaktion') ? 'traderepublic' : null;
      const match = platform ? this.accounts().find((a) => a.platform.toLowerCase() === platform) : undefined;
      if (match) this.accountId.set(match.id);
    }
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
        this.store.refresh();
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
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected discard(run: ImportRun): void {
    this.discardById(run.id);
  }

  protected discardById(id: string): void {
    this.api.discardImport(id).subscribe({
      next: () => {
        if (this.run()?.id === id) this.run.set(null);
        this.store.refresh();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
