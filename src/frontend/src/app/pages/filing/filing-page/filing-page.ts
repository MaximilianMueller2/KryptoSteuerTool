import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { namePage } from '../../../core/navigation/crumbs/page-name';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { OverviewStore } from '../../../core/stores/overview-store';
import { FilingDetail, ReportedRow } from '../../../core/api/models';
import { reportName } from '../report-name';
import { SummaryData, TaxSummary } from '../tax-summary/tax-summary';

/** Ein gespeicherter Krypto-Report: Stand, Ergebnis, Unterlagen zum Herunterladen. */
@Component({
  selector: 'ks-filing-page',
  imports: [Alert, DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIconModule, TaxSummary],
  templateUrl: './filing-page.html',
  styleUrl: './filing-page.scss',
})
export class FilingPage {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);
  private readonly store = inject(OverviewStore);
  private readonly route = inject(ActivatedRoute);

  protected readonly filing = signal<FilingDetail | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly justSaved = signal(this.route.snapshot.queryParamMap.has('neu'));

  /** Summen zum Vergleich mit den Meldungen der Börsen; vor 2026 leer. */
  protected readonly reported = signal<ReportedRow[]>([]);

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
    namePage(() => this.filing() ? reportName(this.filing()!) : null);
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    this.api.filing(id).subscribe({ next: (f) => this.show(f), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  private show(f: FilingDetail): void {
    this.filing.set(f);
    if (f.year >= 2026) this.api.filingReported(f.id).subscribe({ next: (rows) => this.reported.set(rows), error: (e: unknown) => this.error.set(errorMessage(e)) });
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
        void this.router.navigate(['/steuer']);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
