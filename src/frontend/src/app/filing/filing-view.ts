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
        <h2 i18n="@@view.download">Steuerreport herunterladen</h2>
        <p class="sub" i18n="@@view.downloadSub">
          Das PDF enthält alles für die Steuererklärung: Zusammenfassung zum Eintragen (Anlage SO und KAP), Einzelaufstellung aller Verkäufe über alle Konten,
          laufende Einkünfte, Bestand zum 31.12., Protokoll deiner Entscheidungen und die Liste der importierten Dateien. Hänge es der Steuererklärung an.
        </p>
        <div class="row">
          <a matButton="filled" [href]="url('pdf')" download data-testid="pdf"><mat-icon>picture_as_pdf</mat-icon> PDF</a>
          <a matButton="outlined" [href]="url('xlsx')" download data-testid="xlsx"><mat-icon>table_view</mat-icon> Excel</a>
          <a matButton="outlined" [href]="url('csv')" download data-testid="csv"><mat-icon>description</mat-icon> <ng-container i18n="@@view.csv">CSV (Einzelaufstellung)</ng-container></a>
        </div>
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

  protected url(format: 'pdf' | 'xlsx' | 'csv'): string {
    return this.api.filingReportUrl(this.filing()!.id, format);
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
