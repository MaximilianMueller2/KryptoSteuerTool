import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { BudgetView, SavingView } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { euros, monthOf } from '../budget/budget-view';
import { exactEur } from '../spending-view';
import { SplitBar } from '../split-bar/split-bar';
import { dayOf, savingNowOf } from './saving-now-view';

/** Was jeden Monat zurückgelegt wird, gerechnet wie auf einer Rechnung und mit den Überweisungen dahinter. Daneben, was auf dem Zielkonto daraus wurde. */
@Component({ selector: 'ks-saving-now', imports: [MatButtonModule, RouterLink, SplitBar], templateUrl: './saving-now.html', styleUrl: './saving-now.scss' })
export class SavingNow {
  readonly plan = input.required<BudgetView>();
  readonly saving = input<SavingView | null>(null);
  readonly accounts = input<AccountStats[]>([]);

  protected readonly euros = euros;
  protected readonly monthOf = monthOf;
  protected readonly dayOf = dayOf;
  protected readonly eur = exactEur;
  protected readonly view = computed(() => savingNowOf(this.plan(), this.saving(), this.accounts()));
}
