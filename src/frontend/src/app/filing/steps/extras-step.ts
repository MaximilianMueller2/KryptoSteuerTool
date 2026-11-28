import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { FilingDraft } from '../filing-draft';

/** Schritt 5: Angaben, die nicht aus den Importen kommen. Alle sind optional. */
@Component({
  selector: 'ks-extras-step',
  imports: [FormsModule, MatCheckboxModule, MatFormFieldModule, MatInputModule],
  template: `
    <p class="lead" i18n="@@extrasStep.lead">Alles optional. Ohne Angabe rechnet die App mit 0 €.</p>
    <div class="fields">
      <mat-form-field>
        <mat-label i18n="@@extrasStep.loss">Verlustvortrag aus dem Vorjahr (€)</mat-label>
        <input matInput type="number" min="0" step="0.01" name="loss" [ngModel]="draft.lossCarry()" (ngModelChange)="draft.lossCarry.set($event)" data-testid="loss" />
        <mat-hint i18n="@@extrasStep.lossHint">Steht im Bescheid über die Feststellung des verbleibenden Verlustvortrags (private Veräußerungsgeschäfte).</mat-hint>
      </mat-form-field>
      <mat-form-field>
        <mat-label i18n="@@extrasStep.other">Andere private Verkäufe (€)</mat-label>
        <input matInput type="number" step="0.01" name="other" [ngModel]="draft.otherSales()" (ngModelChange)="draft.otherSales.set($event)" data-testid="other" />
        <mat-hint i18n="@@extrasStep.otherHint">Gewinn oder Verlust aus anderen Verkäufen innerhalb eines Jahres, z. B. Gold. Zählt zur Freigrenze von 1.000 €.</mat-hint>
      </mat-form-field>
      <mat-form-field>
        <mat-label i18n="@@extrasStep.expenses">Werbungskosten für Staking und Co. (€)</mat-label>
        <input matInput type="number" min="0" step="0.01" name="expenses" [ngModel]="draft.section22Expenses()" (ngModelChange)="draft.section22Expenses.set($event)" data-testid="expenses" />
        <mat-hint i18n="@@extrasStep.expensesHint">Kosten, die direkt mit Staking- oder Zinserträgen zusammenhängen.</mat-hint>
      </mat-form-field>
      <mat-checkbox name="reform" [ngModel]="draft.reform()" (ngModelChange)="draft.reform.set($event)" data-testid="reform" i18n="@@extrasStep.reform">
        Reform-Entwurf 2027 anwenden (noch nicht beschlossen, nur zur Vorschau)
      </mat-checkbox>
    </div>
  `,
  styles: `
    .lead { margin: 0 0 16px; }
    .fields { display: grid; gap: 20px; max-width: 640px; }
  `,
})
export class ExtrasStep {
  protected readonly draft = inject(FilingDraft);
}
