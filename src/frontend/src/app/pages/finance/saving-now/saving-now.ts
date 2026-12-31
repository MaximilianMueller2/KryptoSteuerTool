import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { BudgetView, SavingView } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { euros, monthOf } from '../budget/budget-view';
import { percentOf } from '../saving-rate/saving-view';
import { SplitBar } from '../split-bar/split-bar';
import { dayOf, savingNowOf } from './saving-now-view';

/** Was jeden Monat fest zurückgelegt wird, was daraus wurde und was nach den üblichen Kosten noch ginge. */
@Component({ selector: 'ks-saving-now', imports: [MatButtonModule, MatIconModule, RouterLink, SplitBar], templateUrl: './saving-now.html', styleUrl: './saving-now.scss' })
export class SavingNow {
  readonly plan = input.required<BudgetView>();
  readonly saving = input<SavingView | null>(null);
  readonly accounts = input<AccountStats[]>([]);

  protected readonly euros = euros;
  protected readonly monthOf = monthOf;
  protected readonly dayOf = dayOf;
  protected readonly percentOf = percentOf;
  protected readonly view = computed(() => savingNowOf(this.plan(), this.saving(), this.accounts()));
}
