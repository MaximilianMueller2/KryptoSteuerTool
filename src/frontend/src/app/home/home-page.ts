import { Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { FilingListItem } from '../api/models';

/** Übersicht: gespeicherte Steuermeldungen untereinander und der Einstieg in eine neue Meldung. */
@Component({
  selector: 'ks-home-page',
  imports: [DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule],
  template: `
    <div class="head">
      <div class="page-head">
        <h1 i18n="@@home.title">Deine Steuermeldungen</h1>
        <p i18n="@@home.lead">
          Eine Steuermeldung fasst alle Konten eines Jahres zusammen: Trade Republic, Bitget und weitere. Sie führt dich Schritt für Schritt
          vom Import bis zum fertigen Steuerreport, den du deiner Steuererklärung anhängst.
        </p>
      </div>
      <a matButton="filled" routerLink="/meldung/neu" class="new" data-testid="new"><mat-icon>add</mat-icon> <ng-container i18n="@@home.new">Neue Steuermeldung</ng-container></a>
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (filings() === null) {
      <mat-progress-bar mode="indeterminate" />
    } @else if (filings()!.length === 0) {
      <section class="panel empty" data-testid="empty">
        <mat-icon>description</mat-icon>
        <h2 i18n="@@home.emptyTitle">Noch keine Steuermeldung</h2>
        <p class="muted" i18n="@@home.emptyText">
          Starte oben rechts mit „Neue Steuermeldung“: Jahr wählen, Exporte deiner Broker hochladen, offene Punkte klären, prüfen und speichern.
          Dauert beim ersten Mal etwa 10 Minuten.
        </p>
        <p class="muted" i18n="@@home.emptyAccounts">
          Tipp: Lege vorher unter <a routerLink="/konten" data-testid="to-accounts">Konten und Bestand</a> alle Börsen, Broker und Wallets mit Kennung und Land an,
          dann musst du in der Meldung nur noch Daten hochladen.
        </p>
      </section>
    } @else {
      <div class="list" data-testid="filings">
        @for (f of filings(); track f.id) {
          <article class="filing" [attr.data-testid]="'filing-' + f.id">
            <div class="top">
              <div class="year">{{ f.year }}</div>
              <div class="grow">
                <a class="title" [routerLink]="['/meldung', f.id]">{{ f.label ?? 'Steuererklärung ' + f.year }}</a>
                <div class="muted small">
                  <ng-container i18n="@@home.savedAt">gespeichert am</ng-container> {{ f.createdAtUtc | date: 'dd.MM.yyyy' }} ·
                  {{ f.accounts }} {{ f.accounts === 1 ? 'Konto' : 'Konten' }}
                  @if (f.taxpayerName) { · {{ f.taxpayerName }} }
                </div>
              </div>
              @if (f.isDraft) {
                <span class="chip warn" data-testid="status" i18n="@@home.draft">Entwurf · {{ f.findings }} offen</span>
              } @else {
                <span class="chip ok" data-testid="status" i18n="@@home.final">Vollständig</span>
              }
            </div>

            <div class="numbers">
              <div><span class="muted small" i18n="@@home.s23">Krypto-Verkäufe (§ 23)</span><strong>{{ f.section23TaxableEur | number: '1.2-2' }} €</strong>
                <span class="muted small"><ng-container i18n="@@home.gain">Gewinn</ng-container> {{ f.section23NetEur | number: '1.2-2' }} €</span></div>
              <div><span class="muted small" i18n="@@home.s22">Staking und Co. (§ 22)</span><strong>{{ f.section22TaxableEur | number: '1.2-2' }} €</strong>
                <span class="muted small" i18n="@@home.taxable">steuerpflichtig</span></div>
              <div><span class="muted small" i18n="@@home.futures">Futures (KAP)</span><strong>{{ f.futuresNetEur | number: '1.2-2' }} €</strong>
                <span class="muted small" i18n="@@home.result">Ergebnis</span></div>
            </div>

            @if (f.dataChanged) {
              <div class="banner warn changed" data-testid="changed"><mat-icon>update</mat-icon>
                <span class="grow" i18n="@@home.changed">Die Daten haben sich seit dem Speichern geändert.</span>
                <a matButton [routerLink]="['/meldung/neu']" [queryParams]="{ ersetzt: f.id }" i18n="@@home.redo">Neu erstellen</a>
              </div>
            }

            <div class="actions">
              <a matButton="tonal" [routerLink]="['/meldung', f.id]" data-testid="open"><mat-icon>visibility</mat-icon> <ng-container i18n="@@home.open">Ansehen</ng-container></a>
              <a matButton="outlined" [href]="url(f.id, 'pdf')" download data-testid="pdf"><mat-icon>picture_as_pdf</mat-icon> PDF</a>
              <a matButton="outlined" [href]="url(f.id, 'xlsx')" download><mat-icon>table_view</mat-icon> Excel</a>
              <a matButton="outlined" [href]="url(f.id, 'zip')" download data-testid="zip"><mat-icon>folder_zip</mat-icon> <ng-container i18n="@@home.zip">Alle Dokumente</ng-container></a>
              <span class="grow"></span>
              <button matButton type="button" class="danger" (click)="remove(f)" data-testid="delete"><mat-icon>delete</mat-icon> <ng-container i18n="@@home.delete">Löschen</ng-container></button>
            </div>
          </article>
        }
      </div>
    }

    @if (store.overview(); as o) {
      <p class="muted facts" data-testid="facts">
        <ng-container i18n="@@home.data">Datenbestand:</ng-container> {{ o.accounts }} <ng-container i18n="@@home.accounts">Konten</ng-container> ·
        {{ o.transactions | number }} <ng-container i18n="@@home.tx">Buchungen</ng-container>
        @if (o.ecbRatesUntil) { · <ng-container i18n="@@home.ecb">EZB-Kurse bis</ng-container> {{ o.ecbRatesUntil | date: 'dd.MM.yyyy' }} }
        · <a routerLink="/konten" i18n="@@home.holdings">Konten und Bestand</a>
      </p>
    }
  `,
  styles: `
    .head { display: flex; gap: 16px; align-items: flex-start; justify-content: space-between; flex-wrap: wrap; }
    .new { margin-top: 12px; }
    .empty { text-align: center; padding: 40px 24px; }
    .empty mat-icon { font-size: 48px; width: 48px; height: 48px; color: var(--mat-sys-primary); }
    .empty p { max-width: 60ch; margin: 8px auto 20px; }
    .list { display: grid; gap: 16px; }
    .filing { background: var(--mat-sys-surface-container); border-radius: 16px; padding: 20px 24px; }
    .top { display: flex; align-items: center; gap: 16px; flex-wrap: wrap; }
    .year { font: var(--mat-sys-headline-small); color: var(--mat-sys-primary); min-width: 64px; }
    .grow { flex: 1; }
    .title { font: var(--mat-sys-title-large); color: inherit; text-decoration: none; }
    .title:hover { text-decoration: underline; }
    .small { font: var(--mat-sys-body-small); }
    .chip { padding: 4px 12px; border-radius: 999px; font: var(--mat-sys-label-large); }
    .chip.ok { background: color-mix(in srgb, #2e7d32 25%, transparent); }
    .chip.warn { background: color-mix(in srgb, #f9a825 25%, transparent); }
    .numbers { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 12px; margin: 16px 0; }
    .numbers div { display: flex; flex-direction: column; padding: 12px 16px; border-radius: 12px; background: var(--mat-sys-surface-container-high); }
    .numbers strong { font: var(--mat-sys-title-large); font-variant-numeric: tabular-nums; margin: 4px 0; }
    .changed { margin: 0 0 12px; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
    .actions a mat-icon, .actions button mat-icon { margin-right: 4px; }
    .danger { color: var(--mat-sys-error); }
    .facts { margin-top: 24px; }
  `,
})
export class HomePage {
  private readonly api = inject(KsApi);
  protected readonly store = inject(OverviewStore);

  protected readonly filings = signal<FilingListItem[] | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.store.refresh();
    this.load();
  }

  private load(): void {
    this.api.filings().subscribe({
      next: (f) => this.filings.set(f),
      error: (e: unknown) => {
        this.filings.set([]);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected url(id: string, format: 'pdf' | 'xlsx' | 'zip'): string {
    return this.api.filingReportUrl(id, format);
  }

  protected remove(f: FilingListItem): void {
    if (!confirm(`„${f.label ?? 'Steuererklärung ' + f.year}“ löschen? Deine importierten Daten bleiben erhalten.`)) return;
    this.api.deleteFiling(f.id).subscribe({ next: () => this.load(), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
