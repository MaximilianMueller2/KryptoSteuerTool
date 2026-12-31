import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { Subscription, map } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { StepperSelectionEvent } from '@angular/cdk/stepper';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { OverviewStore } from '../../../core/stores/overview-store';
import { TaxRunResult } from '../../../core/api/models';
import { FilingDraft } from '../filing-draft';
import { SummaryData, TaxSummary } from '../tax-summary/tax-summary';
import { DataStep } from './data-step/data-step';
import { ReviewStep } from './review-step/review-step';
import { ExtrasStep } from './extras-step/extras-step';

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
    Alert,
    DecimalPipe, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, MatStepperModule, TaxSummary,
    DataStep, ReviewStep, ExtrasStep,
  ],
  templateUrl: './filing-wizard.html',
  styleUrl: './filing-wizard.scss',
})
export class FilingWizard {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly store = inject(OverviewStore);
  protected readonly draft = inject(FilingDraft);
  private request?: Subscription;
  private readonly stepper = viewChild.required<MatStepper>('stepper');

  protected readonly vertical = toSignal(inject(BreakpointObserver).observe('(max-width: 800px)').pipe(map((s) => s.matches)), { initialValue: false });
  protected readonly steps = STEP;
  protected readonly start: number = this.route.snapshot.queryParamMap.get('schritt') === 'pruefen' ? STEP.review : STEP.data;
  protected readonly step = signal<number>(this.start);
  /** Steuererklärung, aus der man zum Klären hierher gekommen ist. */
  protected readonly returnTo = this.route.snapshot.queryParamMap.get('zurueck');
  /** Coin, zu dem ein Hinweis geführt hat. */
  protected readonly coin = this.route.snapshot.queryParamMap.get('coin');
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

  protected useCalculatedLoss(): void {
    this.draft.applyLossCarry();
    this.calculate();
  }

  private calculate(): void {
    this.busy.set(true);
    this.error.set(null);
    this.preview.set(null);
    // Wer zurückgeht und etwas ändert, darf nicht das Ergebnis von vorher sehen.
    this.request?.unsubscribe();
    this.request = this.api.previewTax(this.draft.request()).subscribe({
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
