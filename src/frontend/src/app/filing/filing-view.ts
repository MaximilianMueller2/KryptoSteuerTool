import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { FilingDetail } from '../api/models';
import { reportName } from './report-name';
import { SummaryData, SummaryView } from './summary-view';

/** Ein gespeicherter Krypto-Report: Stand, Ergebnis, Unterlagen zum Herunterladen. */
@Component({
  selector: 'ks-filing-view',
  imports: [DatePipe, RouterLink, MatButtonModule, MatIconModule, SummaryView],
  template: `
    <div class="page-head">
      <a matButton routerLink="/" class="back"><mat-icon>arrow_back</mat-icon> <ng-container i18n="@@view.back">Start</ng-container></a>
      @if (filing(); as f) {
        <h1 data-testid="title">{{ name(f) }}</h1>
        <p><ng-container i18n="@@view.saved">Gespeichert am</ng-container> {{ f.createdAtUtc | date: 'dd.MM.yyyy, HH:mm' }} <ng-container i18n="@@view.clock">Uhr</ng-container></p>
      }
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (filing(); as f) {
      @if (f.dataChanged) {
        <div class="banner warn" data-testid="changed"><mat-icon>update</mat-icon>
          <span class="grow" i18n="@@view.changed">Seit dem Speichern sind neue Daten für {{ f.year }} dazugekommen.</span>
          <a matButton="filled" [routerLink]="['/meldung/neu']" [queryParams]="{ ersetzt: f.id }" data-testid="redo" i18n="@@view.redo">Neu berechnen</a>
        </div>
      }

      @if (f.result.isDraft) {
        <div class="banner warn" data-testid="draft"><mat-icon>edit_note</mat-icon>
          <span class="grow" i18n="@@view.draft">Entwurf: {{ f.result.findings }} {{ f.result.findings === 1 ? 'Punkt ist' : 'Punkte sind' }} noch offen. Kläre sie, bevor du die Unterlagen abgibst.</span>
          <a matButton="filled" routerLink="/meldung/neu" [queryParams]="{ ersetzt: f.id, schritt: 'pruefen' }" data-testid="to-review" i18n="@@view.toReview">Punkte klären</a>
        </div>
      } @else {
        <div class="banner ok" data-testid="final"><mat-icon>check_circle</mat-icon>
          <span class="grow">
            @if (justSaved()) { <ng-container i18n="@@view.justSaved">Gespeichert.</ng-container>&ngsp;}
            <ng-container i18n="@@view.next">Alles geklärt. Deine Steuererklärung übernimmt die Zahlen von selbst.</ng-container>
          </span>
          <a [matButton]="justSaved() ? 'filled' : 'text'" routerLink="/steuererklaerung" data-testid="to-return" i18n="@@view.toReturn">Zur Steuererklärung</a>
        </div>
      }

      <section class="panel">
        @if (summary(); as s) { <ks-summary-view [data]="s" [status]="false" /> }
      </section>

      <section class="panel downloads">
        <h2 i18n="@@view.download">Unterlagen fürs Finanzamt</h2>
        <p class="sub" i18n="@@view.downloadSub">Das Paket enthält alles, was das Finanzamt zum Nachvollziehen braucht. Meist genügt der Report als PDF, den Rest hebst du auf.</p>
        <div class="row">
          <a matButton="filled" [href]="url('zip')" download data-testid="zip"><mat-icon>folder_zip</mat-icon> <ng-container i18n="@@view.zip">Alles als Paket (ZIP)</ng-container></a>
          <a matButton="outlined" [href]="url('pdf')" download data-testid="pdf"><mat-icon>picture_as_pdf</mat-icon> <ng-container i18n="@@view.pdf">Report (PDF)</ng-container></a>
        </div>
        <details class="more" data-testid="single-files">
          <summary i18n="@@view.single">Inhalt des Pakets und einzelne Dateien</summary>
          <p class="muted" i18n="@@view.content">
            Anschreiben, Report mit jeder einzelnen Veräußerung, Kursnachweis und Rechenweg, ein Nachweis je Konto, Excel- und CSV-Tabellen und die unveränderten
            Originaldateien mit Prüfsummen.
          </p>
          <ul class="files">
            <li><span i18n="@@view.sheet">Alle Tabellen</span>
              <a matButton [href]="url('xlsx')" download data-testid="xlsx">Excel</a>
              <a matButton [href]="url('csv')" download data-testid="csv">CSV</a></li>
            @for (a of accounts(); track a.accountId) {
              <li><span><ng-container i18n="@@view.proof">Nachweis</ng-container> {{ a.account }}</span>
                <a matButton [href]="url('pdf', a.accountId)" download [attr.data-testid]="'account-pdf-' + a.account">PDF</a>
                <a matButton [href]="url('xlsx', a.accountId)" download [attr.data-testid]="'account-xlsx-' + a.account">Excel</a></li>
            }
          </ul>
        </details>
      </section>

      <div class="row end">
        <button matButton type="button" class="danger" (click)="remove(f)" data-testid="delete"><mat-icon>delete</mat-icon> <ng-container i18n="@@view.delete">Löschen</ng-container></button>
        <a matButton="outlined" routerLink="/meldung/neu" [queryParams]="{ ersetzt: f.id }" data-testid="edit"><mat-icon>edit</mat-icon> <ng-container i18n="@@view.edit">Bearbeiten</ng-container></a>
      </div>
    }
  `,
  styles: `
    .back { margin-left: -12px; }
    .files { list-style: none; margin: 0; padding: 0; }
    .files li { display: flex; flex-wrap: wrap; align-items: center; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .files span:first-child { flex: 1 1 200px; padding: 8px 0; }
    .end { justify-content: flex-end; }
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

  protected readonly name = reportName;

  protected readonly summary = computed<SummaryData | null>(() => {
    const f = this.filing();
    if (!f) return null;
    return {
      year: f.year, label: reportName(f), taxpayerName: f.taxpayerName, request: f.request,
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
    if (!confirm(`„${reportName(f)}“ löschen? Deine importierten Daten bleiben erhalten.`)) return;
    this.api.deleteFiling(f.id).subscribe({
      next: () => {
        this.store.refresh();
        void this.router.navigate(['/']);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
