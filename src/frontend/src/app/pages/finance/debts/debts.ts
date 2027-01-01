import { Component, computed, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ProtectionView } from '../../../core/api/finance-api';
import { parseAmount } from '../../wealth/amount';
import { euros } from '../budget/budget-view';
import { payoff, spanText } from './debts-view';

/** Schulden: was schnelleres Tilgen an Zinsen und Zeit spart. Ohne Kredit mit Zins und Rate erscheint nichts. */
@Component({ selector: 'ks-debts', imports: [FormsModule, MatFormFieldModule, MatInputModule], templateUrl: './debts.html', styleUrl: './debts.scss' })
export class Debts {
  readonly debts = input.required<ProtectionView['debts']>();
  /** Im Monat frei; daraus entsteht das Beispiel fürs Tilgen. */
  readonly free = input<number | null>(null);

  protected readonly euros = euros;
  protected readonly spanText = spanText;
  protected readonly ownExtra = signal<string | null>(null);
  protected readonly extra = computed(() => this.ownExtra() ?? String(suggested(this.free())));
  protected readonly plan = computed(() => {
    const debts = this.debts();
    const [amount, before] = [/^[\s0]*$/.test(this.extra()) ? 0 : parseAmount(this.extra()), payoff(debts, 0)];
    if (!debts.length) return null;
    const after = amount === null ? null : payoff(debts, amount);
    return { before, after, amount, saved: before && after ? before.interest - after.interest : null, sooner: before && after ? before.months - after.months : null, dearest: [...debts].sort((a, b) => b.rate - a.rate)[0] };
  });
}

/** Die Hälfte des freien Geldes, auf 10 € gerundet; sonst 50 € als Beispiel. */
const suggested = (free: number | null): number => (free !== null && free >= 40 ? Math.round(free / 20) * 10 : 50);
