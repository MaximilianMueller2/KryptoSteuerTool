import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { BudgetView, PlanSettings, SavingView } from '../../../core/api/finance-api';
import { parseAmount } from '../../wealth/amount';
import { keptOf } from '../saving-now/saving-now-view';
import { euros, monthOf, monthsText, partsOf } from './budget-view';

/** Was im Monat bleibt und wie lange die Reserve reicht. */
@Component({ selector: 'ks-budget', imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule], templateUrl: './budget.html', styleUrl: './budget.scss' })
export class Budget {
  readonly view = input.required<BudgetView>();
  readonly saving = input<SavingView | null>(null);
  readonly busy = input(false);
  readonly saved = output<PlanSettings>();

  protected readonly euros = euros;
  protected readonly monthOf = monthOf;
  protected readonly choices = Array.from({ length: 12 }, (_, i) => i + 1);
  protected readonly monthsWord = (m: number): string => (m === 1 ? '1 Monat' : `${m} Monate`);
  protected readonly parts = computed(() => partsOf(this.view(), keptOf(this.view(), this.saving())));
  protected readonly lasts = computed(() => (this.view().reserve?.months == null ? null : monthsText(this.view().reserve!.months!)));
  protected readonly filled = computed(() => {
    const r = this.view().reserve;
    return r?.target ? Math.max(0, Math.min(100, (r.available / r.target) * 100)) : null;
  });

  // Eigene Eingabe; neue Daten setzen sie nie zurück.
  protected readonly editing = signal(false);
  protected readonly income = signal('');
  protected readonly value = computed(() => parseAmount(this.income()));

  protected edit(): void {
    // Gemessenes ist nur auf den Euro genau, die eigene Angabe bleibt, wie sie war.
    this.income.set(this.view().income?.toLocaleString('de-DE', { maximumFractionDigits: this.view().incomeStated ? 2 : 0 }) ?? '');
    this.editing.set(true);
  }

  protected save(income: number | null): void {
    if (this.busy() || income === 0) return;
    this.saved.emit({ income, reserveMonths: this.view().reserveAutomatic ? null : (this.view().reserve?.targetMonths ?? this.view().reserveMonths) });
    this.editing.set(false);
  }

  protected setMonths(reserveMonths: number | null): void {
    this.saved.emit({ income: this.view().incomeStated ? this.view().income : null, reserveMonths });
  }
}
