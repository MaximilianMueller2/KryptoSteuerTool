import { Component, computed, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { OverviewStore } from '../../api/overview-store';
import { FilingDraft } from '../filing-draft';

/** Schritt 1: Für welches Jahr ist die Meldung, wie heißt sie, wessen Name steht auf dem Deckblatt? */
@Component({
  selector: 'ks-year-step',
  imports: [FormsModule, MatFormFieldModule, MatInputModule],
  template: `
    <p class="lead" i18n="@@yearStep.lead">Für welches Jahr erstellst du die Steuermeldung?</p>
    <div class="years" data-testid="years">
      @for (y of years(); track y) {
        <button type="button" class="year" [class.selected]="y === draft.year()" (click)="draft.year.set(y)" [attr.data-testid]="'year-' + y">
          <strong>{{ y }}</strong>
          <span>{{ hasData(y) ? 'Daten vorhanden' : 'noch keine Daten' }}</span>
        </button>
      }
    </div>

    <div class="row fields">
      <mat-form-field>
        <mat-label i18n="@@yearStep.label">Bezeichnung</mat-label>
        <input matInput name="label" [ngModel]="draft.label()" (ngModelChange)="draft.label.set($event)" [placeholder]="'Steuererklärung ' + draft.year()" data-testid="label" />
        <mat-hint i18n="@@yearStep.labelHint">So erscheint die Meldung in deiner Übersicht.</mat-hint>
      </mat-form-field>
      <mat-form-field>
        <mat-label i18n="@@yearStep.name">Dein Name (für das Deckblatt)</mat-label>
        <input matInput name="taxpayer" autocomplete="name" [ngModel]="draft.taxpayerName()" (ngModelChange)="draft.taxpayerName.set($event)" data-testid="name" />
        <mat-hint i18n="@@yearStep.nameHint">Optional</mat-hint>
      </mat-form-field>
    </div>
  `,
  styles: `
    .lead { margin: 0 0 16px; }
    .years { display: flex; flex-wrap: wrap; gap: 12px; margin-bottom: 24px; }
    .year {
      display: flex; flex-direction: column; align-items: flex-start; gap: 2px; min-width: 140px; padding: 14px 18px; border-radius: 12px;
      border: 1.5px solid var(--mat-sys-outline-variant); background: var(--mat-sys-surface-container-low); color: inherit; cursor: pointer; text-align: left;
    }
    .year strong { font: var(--mat-sys-title-large); }
    .year span { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .year.selected { border-color: var(--mat-sys-primary); background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .fields mat-form-field { min-width: 280px; }
  `,
})
export class YearStep {
  protected readonly draft = inject(FilingDraft);
  private readonly store = inject(OverviewStore);

  /** Jahre mit Daten plus die letzten vier Jahre, damit man auch vor dem ersten Import (und für Nachzügler-Jahre) ein Jahr wählen kann. */
  protected readonly years = computed(() => {
    const now = new Date().getFullYear();
    const all = new Set([...(this.store.overview()?.years ?? []), now - 3, now - 2, now - 1, now]);
    return [...all].sort((a, b) => a - b);
  });

  protected hasData(year: number): boolean {
    return this.store.overview()?.years.includes(year) ?? false;
  }
}
