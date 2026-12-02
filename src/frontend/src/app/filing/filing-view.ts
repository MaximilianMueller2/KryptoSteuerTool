import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { FilingDetail } from '../api/models';
import { SummaryData, SummaryView } from './summary-view';

/** Eine gespeicherte Steuermeldung: Angaben, Ergebnis, Downloads. */
@Component({
  selector: 'ks-filing-view',
  imports: [DatePipe, RouterLink, MatButtonModule, MatIconModule, SummaryView],
  template: `
    <div class="page-head">
      <a matButton routerLink="/" class="back"><mat-icon>arrow_back</mat-icon> <ng-container i18n="@@view.back">Zur Übersicht</ng-container></a>
      @if (filing(); as f) {
        <h1 data-testid="title">{{ f.label ?? 'Steuererklärung ' + f.year }}</h1>
        <p><ng-container i18n="@@view.saved">Gespeichert am</ng-container> {{ f.createdAtUtc | date: 'dd.MM.yyyy, HH:mm' }} · <ng-container i18n="@@view.year">Steuerjahr</ng-container> {{ f.year }}</p>
      }
    </div>

    @if (justSaved()) {
      <div class="banner ok" data-testid="saved"><mat-icon>check_circle</mat-icon>
        <span class="grow" i18n="@@view.justSaved">Gespeichert. Lade jetzt den Steuerreport herunter und hänge ihn deiner Steuererklärung an.</span>
      </div>
    }
    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (filing(); as f) {
      @if (f.dataChanged) {
        <div class="banner warn" data-testid="changed"><mat-icon>update</mat-icon>
          <span class="grow" i18n="@@view.changed">Seit dem Speichern haben sich die Daten für {{ f.year }} geändert (neue Importe, Kurse oder Entscheidungen). Erstelle die Meldung neu, damit sie aktuell ist.</span>
          <a matButton="filled" [routerLink]="['/meldung/neu']" [queryParams]="{ ersetzt: f.id }" data-testid="redo" i18n="@@view.redo">Neu erstellen</a>
        </div>
      }

      <section class="panel downloads">
        <h2 i18n="@@view.download">Unterlagen fürs Finanzamt</h2>
        <p class="sub" i18n="@@view.downloadSub">
          Das Unterlagenpaket (ZIP) enthält alles, was das Finanzamt zum Nachvollziehen braucht: ein Anschreiben mit Ergebnis, Konten und Anlagenverzeichnis,
          den Steuerreport (Zusammenfassung zum Eintragen, Kontenverzeichnis, Einzelaufstellung mit Gebühren und Anschaffungs-ID, Einkünfte, Futures,
          Transfers, Bestandsentwicklung, Kursnachweis, Verfahrensdokumentation), einen Kontonachweis je Börse, Excel/CSV, die unveränderten Originaldateien
          und SHA-256-Prüfsummen.
        </p>
        @if (f.result.isDraft) {
          <div class="banner warn" data-testid="draft-hint"><mat-icon>warning</mat-icon>
            <span class="grow" i18n="@@view.draftHint">Die Meldung ist ein Entwurf mit offenen Punkten. Kläre sie im Schritt „Prüfen“ und erstelle die Meldung neu, bevor du die Unterlagen abgibst.</span>
          </div>
        }
        <div class="row">
          <a matButton="filled" [href]="url('zip')" download data-testid="zip"><mat-icon>folder_zip</mat-icon> <ng-container i18n="@@view.zip">Unterlagenpaket (ZIP)</ng-container></a>
          <a matButton="outlined" [href]="url('pdf')" download data-testid="pdf"><mat-icon>picture_as_pdf</mat-icon> <ng-container i18n="@@view.pdf">Gesamtreport PDF</ng-container></a>
          <a matButton="outlined" [href]="url('xlsx')" download data-testid="xlsx"><mat-icon>table_view</mat-icon> Excel</a>
          <a matButton="outlined" [href]="url('csv')" download data-testid="csv"><mat-icon>description</mat-icon> <ng-container i18n="@@view.csv">CSV (Einzelaufstellung)</ng-container></a>
        </div>

        @if (accounts().length) {
          <h3 i18n="@@view.perAccount">Ein Nachweis je Börse</h3>
          <p class="sub" i18n="@@view.perAccountSub">
            Jedes Dokument enthält nur die Buchungen dieser Börse oder Wallet: Verkäufe mit Haltedauer und Gebühren, Einkünfte, Futures je Monat und den Bestand.
            Die Summen der Nachweise ergeben zusammen den Gesamtreport. Lege sie der Steuererklärung zusammen mit dem Gesamtreport bei.
          </p>
          <table class="data accounts">
            <tbody>
              @for (a of accounts(); track a.accountId) {
                <tr>
                  <td class="name">{{ a.account }}</td>
                  <td class="actions">
                    <a matButton [href]="url('pdf', a.accountId)" download [attr.data-testid]="'account-pdf-' + a.account"><mat-icon>picture_as_pdf</mat-icon> PDF</a>
                    <a matButton [href]="url('xlsx', a.accountId)" download [attr.data-testid]="'account-xlsx-' + a.account"><mat-icon>table_view</mat-icon> Excel</a>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        }
      </section>

      <section class="panel">
        @if (summary(); as s) { <ks-summary-view [data]="s" /> }
      </section>

      <div class="row end">
        <a matButton="outlined" [routerLink]="['/meldung/neu']" [queryParams]="{ von: f.id }" i18n="@@view.copy">Als Vorlage für eine neue Meldung</a>
        <button matButton type="button" class="danger" (click)="remove(f)" data-testid="delete"><mat-icon>delete</mat-icon> <ng-container i18n="@@view.delete">Löschen</ng-container></button>
      </div>
    }
  `,
  styles: `
    .back { margin-left: -12px; }
    .downloads a mat-icon { margin-right: 4px; }
    .downloads h3 { margin: 20px 0 4px; font-size: 1rem; }
    .accounts td.name { font-weight: 500; }
    .accounts td.actions { text-align: right; white-space: nowrap; }
    .end { justify-content: flex-end; }
    .danger { color: var(--mat-sys-error); }
  `,
})
export class FilingView {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);
  private readonly store = inject(OverviewStore);
  private readonly route = inject(ActivatedRoute);

  protected readonly filing = signal<FilingDetail | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly justSaved = signal(this.route.snapshot.queryParamMap.has('neu'));

  protected readonly summary = computed<SummaryData | null>(() => {
    const f = this.filing();
    if (!f) return null;
    return {
      year: f.year, label: f.label ?? `Steuererklärung ${f.year}`, taxpayerName: f.taxpayerName, request: f.request,
      summary: f.result.summary, byAccount: f.result.byAccount, findings: f.result.findings, isDraft: f.result.isDraft,
    };
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    this.api.filing(id).subscribe({ next: (f) => this.filing.set(f), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  /** Konten mit Buchungen im Jahr – für jedes gibt es einen eigenen Nachweis. */
  protected readonly accounts = computed(() =>
    (this.filing()?.result.byAccount ?? []).filter((a) => a.disposals > 0 || a.incomes > 0 || a.futuresRecords > 0));

  protected url(format: 'pdf' | 'xlsx' | 'csv' | 'zip', accountId?: string): string {
    return this.api.filingReportUrl(this.filing()!.id, format, accountId);
  }

  protected remove(f: FilingDetail): void {
    if (!confirm(`„${f.label ?? 'Steuererklärung ' + f.year}“ löschen? Deine importierten Daten bleiben erhalten.`)) return;
    this.api.deleteFiling(f.id).subscribe({
      next: () => {
        this.store.refresh();
        void this.router.navigate(['/']);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
