import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { StepperSelectionEvent } from '@angular/cdk/stepper';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { TaxRunResult } from '../api/models';
import { FilingDraft } from './filing-draft';
import { SummaryData, SummaryView } from './summary-view';
import { YearStep } from './steps/year-step';
import { DataStep } from './steps/data-step';
import { PricesStep } from './steps/prices-step';
import { ReviewStep } from './steps/review-step';
import { ExtrasStep } from './steps/extras-step';

export const SUMMARY_STEP = 5;

/** Formularstrecke für eine Steuermeldung: Jahr → Konten & Daten → Euro-Kurse → Prüfen → Zusatzangaben → Zusammenfassung → Speichern. */
@Component({
  selector: 'ks-filing-wizard',
  providers: [FilingDraft],
  imports: [
    RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, MatStepperModule, SummaryView,
    YearStep, DataStep, PricesStep, ReviewStep, ExtrasStep,
  ],
  template: `
    <div class="page-head">
      <a matButton routerLink="/" class="back"><mat-icon>arrow_back</mat-icon> <ng-container i18n="@@wizard.back">Zur Übersicht</ng-container></a>
      <h1 i18n="@@wizard.title">Neue Steuermeldung</h1>
      <p i18n="@@wizard.lead">Gehe die Schritte der Reihe nach durch. Am Ende siehst du alle Angaben und das Ergebnis und speicherst die Meldung.</p>
    </div>

    <mat-stepper #stepper class="panel stepper" [orientation]="vertical() ? 'vertical' : 'horizontal'" labelPosition="bottom" (selectionChange)="onStep($event)">
      <ng-template matStepperIcon="edit"><mat-icon>check</mat-icon></ng-template>
      <ng-template matStepperIcon="done"><mat-icon>check</mat-icon></ng-template>
      <mat-step i18n-label="@@wizard.s1" label="Steuerjahr">
        <ks-year-step />
        <div class="nav"><button matButton="filled" matStepperNext data-testid="next-1" i18n="@@wizard.next">Weiter</button></div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s2" label="Konten & Daten">
        <ks-data-step />
        <div class="nav">
          <button matButton matStepperPrevious i18n="@@wizard.prev">Zurück</button>
          <button matButton="filled" matStepperNext data-testid="next-2" i18n="@@wizard.next2">Weiter</button>
        </div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s3" label="Euro-Kurse">
        <ks-prices-step [active]="step() === 2" />
        <div class="nav">
          <button matButton matStepperPrevious i18n="@@wizard.prev2">Zurück</button>
          <button matButton="filled" matStepperNext data-testid="next-3" i18n="@@wizard.next3">Weiter</button>
        </div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s4" label="Prüfen">
        <ks-review-step [active]="step() === 3" />
        <div class="nav">
          <button matButton matStepperPrevious i18n="@@wizard.prev3">Zurück</button>
          <button matButton="filled" matStepperNext data-testid="next-4" i18n="@@wizard.next4">Weiter</button>
        </div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s5" label="Zusatzangaben" optional>
        <ks-extras-step />
        <div class="nav">
          <button matButton matStepperPrevious i18n="@@wizard.prev4">Zurück</button>
          <button matButton="filled" matStepperNext data-testid="next-5" i18n="@@wizard.toSummary">Zur Zusammenfassung</button>
        </div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s6" label="Zusammenfassung">
        @if (busy()) { <mat-progress-bar mode="indeterminate" /> }
        @if (error(); as e) {
          <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
        }
        @if (summary(); as s) {
          <ks-summary-view [data]="s" [accounts]="store.overview()?.accountStats ?? []" [editable]="true" (edit)="goTo($event)" />
          <div class="nav save">
            <button matButton matStepperPrevious i18n="@@wizard.prev5">Zurück</button>
            <button matButton="filled" type="button" [disabled]="saving()" (click)="save()" data-testid="save">
              <mat-icon>save</mat-icon>
              @if (replaces()) {
                <ng-container i18n="@@wizard.saveReplace">Speichern und alte Meldung ersetzen</ng-container>
              } @else if (s.isDraft) {
                <ng-container i18n="@@wizard.saveDraft">Als Entwurf speichern</ng-container>
              } @else {
                <ng-container i18n="@@wizard.save">Steuermeldung speichern</ng-container>
              }
            </button>
          </div>
        }
      </mat-step>
    </mat-stepper>
  `,
  styles: `
    .back { margin-left: -12px; }
    .stepper { padding: 8px 8px 16px; }
    .nav { display: flex; gap: 12px; justify-content: flex-end; margin-top: 24px; }
    .save { border-top: 1px solid var(--mat-sys-outline-variant); padding-top: 16px; }
    :host ::ng-deep .mat-horizontal-content-container { padding: 0 16px 8px; }
    :host ::ng-deep .mat-step-header .mat-step-icon-selected { background: var(--mat-sys-primary); }
    :host ::ng-deep .mat-step-icon mat-icon { font-size: 16px; width: 16px; height: 16px; }
  `,
})
export class FilingWizard {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly store = inject(OverviewStore);
  protected readonly draft = inject(FilingDraft);
  private readonly stepper = viewChild.required<MatStepper>('stepper');

  protected readonly vertical = toSignal(inject(BreakpointObserver).observe('(max-width: 800px)').pipe(map((s) => s.matches)), { initialValue: false });
  protected readonly step = signal(0);
  protected readonly busy = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly preview = signal<TaxRunResult | null>(null);
  protected readonly replaces = signal<string | null>(null);

  protected readonly summary = computed<SummaryData | null>(() => {
    const p = this.preview();
    if (!p) return null;
    return {
      year: p.year, label: this.draft.effectiveLabel(), taxpayerName: this.draft.taxpayerName().trim() || null, request: this.draft.request(),
      summary: p.summary, byAccount: p.byAccount, findings: p.counts.findings, isDraft: p.isDraft, nonCrypto: p.nonCrypto,
    };
  });

  constructor() {
    this.store.refresh();
    const params = this.route.snapshot.queryParamMap;
    const year = Number(params.get('jahr'));
    if (year > 2000) this.draft.year.set(year);
    // „von“: Angaben einer Meldung als Vorlage übernehmen; „ersetzt“: zusätzlich die alte Meldung nach dem Speichern löschen.
    this.replaces.set(params.get('ersetzt'));
    const from = params.get('ersetzt') ?? params.get('von');
    if (from) this.api.filing(from).subscribe({ next: (f) => this.draft.load(f), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected onStep(event: StepperSelectionEvent): void {
    this.step.set(event.selectedIndex);
    if (event.selectedIndex === SUMMARY_STEP) this.calculate();
  }

  protected goTo(index: number): void {
    this.stepper().selectedIndex = index;
  }

  private calculate(): void {
    this.busy.set(true);
    this.error.set(null);
    this.preview.set(null);
    this.api.previewTax(this.draft.request()).subscribe({
      next: (p) => {
        this.preview.set(p);
        this.busy.set(false);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected save(): void {
    this.saving.set(true);
    this.error.set(null);
    this.api.saveFiling(this.draft.request(), this.draft.effectiveLabel(), this.draft.taxpayerName().trim() || null).subscribe({
      next: (f) => {
        const done = () => {
          this.saving.set(false);
          this.store.refresh();
          void this.router.navigate(['/meldung', f.id], { queryParams: { neu: 1 } });
        };
        // Die alte Meldung erst löschen, wenn die neue sicher gespeichert ist.
        const old = this.replaces();
        if (old) this.api.deleteFiling(old).subscribe({ next: done, error: done });
        else done();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.saving.set(false);
      },
    });
  }
}
