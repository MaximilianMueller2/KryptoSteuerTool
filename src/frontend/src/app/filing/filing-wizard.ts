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
import { DataStep } from './steps/data-step';
import { ReviewStep } from './steps/review-step';
import { ExtrasStep } from './steps/extras-step';

/** Schritte der Strecke; die Reihenfolge entspricht dem Stepper. */
export const STEP = { data: 0, review: 1, extras: 2, result: 3 } as const;

/**
 * „Krypto prüfen“: Jahr und Daten → Prüfen → Zusatzangaben → Ergebnis → als Krypto-Report speichern.
 * `?jahr=` wählt das Jahr, `?ersetzt=` lädt einen gespeicherten Report und ersetzt ihn, `?schritt=pruefen` beginnt beim Prüfen,
 * `?zurueck=` nennt die Steuererklärung, aus der man gekommen ist.
 */
@Component({
  selector: 'ks-filing-wizard',
  providers: [FilingDraft],
  imports: [
    RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, MatStepperModule, SummaryView,
    DataStep, ReviewStep, ExtrasStep,
  ],
  template: `
    <div class="page-head">
      @if (returnTo) {
        <a matButton [routerLink]="['/steuererklaerung', returnTo]" class="back" data-testid="back-to-return"><mat-icon>arrow_back</mat-icon> <ng-container i18n="@@wizard.backReturn">Zurück zur Steuererklärung</ng-container></a>
      } @else {
        <a matButton routerLink="/" class="back"><mat-icon>arrow_back</mat-icon> <ng-container i18n="@@wizard.back">Start</ng-container></a>
      }
      <h1><ng-container i18n="@@wizard.title">Krypto prüfen</ng-container> {{ draft.year() }}</h1>
    </div>

    <mat-stepper #stepper class="panel stepper" [orientation]="vertical() ? 'vertical' : 'horizontal'" labelPosition="bottom" [selectedIndex]="start" (selectionChange)="onStep($event)">
      <ng-template matStepperIcon="edit"><mat-icon>check</mat-icon></ng-template>
      <ng-template matStepperIcon="done"><mat-icon>check</mat-icon></ng-template>
      <mat-step i18n-label="@@wizard.s1" label="Jahr und Daten">
        <ks-data-step #data [uploading]="uploading()" />
        <div class="nav">
          @if (data.waiting()) { <span class="muted" data-testid="waiting" i18n="@@wizard.waiting">Übernimm erst die hochgeladenen Dateien oder brich ab.</span> }
          <button matButton="filled" matStepperNext [disabled]="data.waiting()" data-testid="next-1" i18n="@@wizard.next">Weiter</button>
        </div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s2" label="Prüfen">
        <ks-review-step [active]="step() === steps.review" (toData)="uploading.set(true); goTo(steps.data)" />
        <div class="nav">
          <button matButton matStepperPrevious i18n="@@wizard.prev">Zurück</button>
          @if (returnTo) {
            <a matButton="filled" [routerLink]="['/steuererklaerung', returnTo]" data-testid="done-to-return" i18n="@@wizard.doneReturn">Fertig, zur Steuererklärung</a>
          } @else {
            <button matButton="filled" matStepperNext data-testid="next-2" i18n="@@wizard.next2">Weiter</button>
          }
        </div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s3" label="Zusatzangaben">
        <ks-extras-step />
        <div class="nav">
          <button matButton matStepperPrevious i18n="@@wizard.prev2">Zurück</button>
          <button matButton="filled" matStepperNext data-testid="next-3" i18n="@@wizard.toSummary">Ergebnis ansehen</button>
        </div>
      </mat-step>
      <mat-step i18n-label="@@wizard.s4" label="Ergebnis">
        @if (busy()) { <mat-progress-bar mode="indeterminate" /> }
        @if (error(); as e) {
          <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
        }
        @if (summary(); as s) {
          <ks-summary-view [data]="s" (toReview)="goTo(steps.review)" />
          <div class="nav save">
            <button matButton matStepperPrevious i18n="@@wizard.prev3">Zurück</button>
            <button matButton="filled" type="button" [disabled]="saving()" (click)="save()" data-testid="save">
              <mat-icon>save</mat-icon>
              @if (s.isDraft) {
                <ng-container i18n="@@wizard.saveDraft">Als Entwurf speichern</ng-container>
              } @else if (replaces()) {
                <ng-container i18n="@@wizard.saveReplace">Änderungen speichern</ng-container>
              } @else {
                <ng-container i18n="@@wizard.save">Krypto-Report speichern</ng-container>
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
    .nav { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; justify-content: flex-end; margin-top: 24px; }
    .save { border-top: 1px solid var(--mat-sys-outline-variant); padding-top: 16px; }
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
  protected readonly steps = STEP;
  protected readonly start: number = this.route.snapshot.queryParamMap.get('schritt') === 'pruefen' ? STEP.review : STEP.data;
  protected readonly step = signal<number>(this.start);
  /** Steuererklärung, aus der man zum Klären hierher gekommen ist. */
  protected readonly returnTo = this.route.snapshot.queryParamMap.get('zurueck');
  protected readonly uploading = signal(false);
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
    const replaced = params.get('ersetzt');
    this.replaces.set(replaced);
    if (replaced) this.api.filing(replaced).subscribe({ next: (f) => this.draft.load(f), error: (e: unknown) => this.error.set(errorMessage(e)) });
    else this.prefillName();
  }

  /** Gibt es genau eine Person mit Steuerprofil, steht ihr Name schon da. */
  private prefillName(): void {
    this.api.taxProfiles().subscribe({
      next: ({ profiles }) => {
        const persons = profiles.filter((p) => p.kind === 'Person' && p.readable);
        if (persons.length === 1 && !this.draft.taxpayerName()) this.draft.taxpayerName.set(persons[0].displayName);
      },
      error: () => undefined,
    });
  }

  protected onStep(event: StepperSelectionEvent): void {
    this.step.set(event.selectedIndex);
    if (event.selectedIndex !== STEP.data) this.uploading.set(false);
    if (event.selectedIndex === STEP.result) this.calculate();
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
        // Den alten Report erst löschen, wenn der neue sicher gespeichert ist.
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
