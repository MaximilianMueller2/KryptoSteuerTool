import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { BudgetView } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';
import { earlySaving, stepsOf } from './money-steps-view';

/** Wohin das freie Geld der Reihe nach geht. */
@Component({ selector: 'ks-money-steps', imports: [MatIconModule], templateUrl: './money-steps.html', styleUrl: './money-steps.scss' })
export class MoneySteps {
  readonly view = input.required<BudgetView>();
  protected readonly euros = euros;
  protected readonly rows = computed(() => stepsOf(this.view().steps));
  protected readonly early = computed(() => earlySaving(this.view(), this.rows()));
}
