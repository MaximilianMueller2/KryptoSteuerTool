import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { GoalInput } from '../../../core/api/finance-api';
import { parseAmount } from '../../wealth/amount';

const text = (v: number) => (v ? v.toLocaleString('de-DE', { maximumFractionDigits: 2 }) : '');

/** Sparziel anlegen oder ändern. `initial` bleibt beim Bearbeiten dasselbe Objekt, neue Daten der Seite setzen die Eingaben also nicht zurück. */
@Component({ selector: 'ks-goal-form', imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSelectModule], templateUrl: './goal-form.html', styleUrl: './goal-form.scss' })
export class GoalForm {
  readonly initial = input.required<GoalInput>();
  readonly accounts = input<{ id: string; name: string }[]>([]);
  readonly busy = input(false);
  readonly saved = output<GoalInput>();
  readonly cancelled = output<void>();

  protected readonly today = new Date().toISOString().slice(0, 10);
  protected readonly name = linkedSignal(() => this.initial().name);
  protected readonly target = linkedSignal(() => text(this.initial().target));
  protected readonly by = linkedSignal(() => this.initial().by ?? '');
  protected readonly stand = linkedSignal(() => text(this.initial().saved));
  protected readonly account = linkedSignal(() => this.initial().accountId ?? '');

  private readonly value = computed<GoalInput | null>(() => {
    const [target, saved] = [parseAmount(this.target()), this.account() || !this.stand().trim() ? 0 : parseAmount(this.stand())];
    return this.name().trim() && target && saved !== null ? { id: this.initial().id, name: this.name().trim(), target, by: this.by() || null, saved, accountId: this.account() || null } : null;
  });
  protected readonly valid = computed(() => this.value() !== null);

  protected submit(): void {
    if (this.value() && !this.busy()) this.saved.emit(this.value()!);
  }
}
