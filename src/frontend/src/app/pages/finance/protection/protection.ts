import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { CoverKind, ProtectionView } from '../../../core/api/finance-api';
import { parseAmount } from '../../wealth/amount';
import { euros } from '../budget/budget-view';
import { coverRow, payoff, spanText } from './protection-view';

export interface CoverAnswer { kind: CoverKind; has: boolean | null }

/** Versicherungen und Schulden: was bezahlt wird, was unbekannt ist und was schnelleres Tilgen an Zinsen spart. Ohne Urteil, wer welche Versicherung braucht. */
@Component({ selector: 'ks-protection', imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule], templateUrl: './protection.html', styleUrl: './protection.scss' })
export class Protection {
  readonly view = input.required<ProtectionView>();
  /** Im Monat frei; daraus entsteht das Beispiel fürs Tilgen. */
  readonly free = input<number | null>(null);
  readonly busy = input(false);
  readonly answered = output<CoverAnswer>();

  protected readonly euros = euros;
  protected readonly spanText = spanText;
  protected readonly rows = computed(() => this.view().covers.map(coverRow));
  protected readonly smallSum = computed(() => this.view().small.reduce((s, c) => s + c.perYear, 0));

  protected readonly ownExtra = signal<string | null>(null);
  protected readonly extra = computed(() => this.ownExtra() ?? String(suggested(this.free())));
  protected readonly plan = computed(() => {
    const debts = this.view().debts;
    const [amount, before] = [/^[\s0]*$/.test(this.extra()) ? 0 : parseAmount(this.extra()), payoff(debts, 0)];
    if (!debts.length) return null;
    const after = amount === null ? null : payoff(debts, amount);
    return { before, after, amount, saved: before && after ? before.interest - after.interest : null, sooner: before && after ? before.months - after.months : null, dearest: [...debts].sort((a, b) => b.rate - a.rate)[0] };
  });
}

/** Die Hälfte des freien Geldes, auf 10 € gerundet; sonst 50 € als Beispiel. */
const suggested = (free: number | null): number => (free !== null && free >= 40 ? Math.round(free / 20) * 10 : 50);
