import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { CoverKind, LifeFacts, ProtectionView } from '../../../core/api/finance-api';
import { parseAmount } from '../../wealth/amount';
import { euros } from '../budget/budget-view';
import { START, WORK, coverRow, payoff, spanText } from './protection-view';

export interface CoverAnswer { kind: CoverKind; has: boolean | null }

/** Absicherung: welche Versicherungen zur Lebenslage gehören, was kleine kosten und was schnelleres Tilgen spart. */
@Component({ selector: 'ks-protection', imports: [FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule], templateUrl: './protection.html', styleUrl: './protection.scss' })
export class Protection {
  readonly view = input.required<ProtectionView>();
  /** Im Monat frei; daraus entsteht der Vorschlag fürs Tilgen. */
  readonly free = input<number | null>(null);
  readonly busy = input(false);
  readonly lifeSaved = output<LifeFacts | null>();
  readonly answered = output<CoverAnswer>();

  protected readonly euros = euros;
  protected readonly spanText = spanText;
  protected readonly work = WORK;
  protected readonly rows = computed(() => this.view().covers.map(coverRow));
  protected readonly smallSum = computed(() => this.view().small.reduce((s, c) => s + c.perYear, 0));

  // Eigene Eingaben; nur wirklich andere Angaben des Servers ersetzen sie.
  private readonly known = computed(() => this.view().life, { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) });
  protected readonly draft = linkedSignal(() => this.known() ?? START);
  protected readonly editing = signal(false);
  protected readonly lifeText = computed(() => {
    const l = this.known();
    return l && [WORK.find((w) => w.id === l.work)!.label, l.dependants ? 'andere leben von deinem Einkommen' : null, l.home ? 'eigene Immobilie' : null, l.car ? 'eigenes Fahrzeug' : null].filter(Boolean).join(', ');
  });

  protected readonly ownExtra = signal<string | null>(null);
  protected readonly extra = computed(() => this.ownExtra() ?? String(suggested(this.free())));
  protected readonly plan = computed(() => {
    const debts = this.view().debts;
    const [amount, before] = [/^[\s0]*$/.test(this.extra()) ? 0 : parseAmount(this.extra()), payoff(debts, 0)];
    if (!debts.length) return null;
    const after = amount === null ? null : payoff(debts, amount);
    return { before, after, amount, saved: before && after ? before.interest - after.interest : null, sooner: before && after ? before.months - after.months : null, dearest: [...debts].sort((a, b) => b.rate - a.rate)[0] };
  });

  protected set(change: Partial<LifeFacts>): void {
    this.draft.update((d) => ({ ...d, ...change }));
  }

  protected save(): void {
    if (this.busy()) return;
    this.lifeSaved.emit(this.draft());
    this.editing.set(false);
  }
}

/** Die Hälfte des freien Geldes, auf 10 € gerundet; sonst 50 € als Beispiel. */
const suggested = (free: number | null): number => (free !== null && free >= 40 ? Math.round(free / 20) * 10 : 50);
