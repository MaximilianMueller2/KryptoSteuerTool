import { Component, computed, input, output, signal } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { InputField } from './catalog';
import { formatAmount, parseAmount } from './money';

/** Zahlenfeld für Euro, Tage oder Kilometer; nimmt Beträge an, wie sie auf Bescheinigungen stehen (1.234,56). */
@Component({
  selector: 'ks-amount-field',
  imports: [MatFormFieldModule, MatInputModule],
  template: `
    <mat-form-field subscriptSizing="dynamic">
      <mat-label>{{ field().label }}</mat-label>
      <input matInput inputmode="decimal" autocomplete="off" [value]="shown()" (change)="commit($any($event.target).value)"
        [attr.data-testid]="'in-' + field().key" [attr.aria-invalid]="invalid() ? true : null" />
      <span matTextSuffix>{{ field().unit ?? '€' }}</span>
      <mat-hint [class.bad]="invalid()">{{ invalid() ? problem() : field().hint }}</mat-hint>
    </mat-form-field>
  `,
  styles: `
    mat-form-field { width: 100%; }
    [matTextSuffix] { padding-left: 6px; }
    .bad { color: var(--mat-sys-error); }
  `,
})
export class AmountField {
  readonly field = input.required<InputField>();
  readonly value = input<number | null | undefined>(null);
  readonly changed = output<number | null>();

  private readonly typed = signal<string | null>(null);
  protected readonly invalid = computed(() => this.typed() !== null);
  protected readonly shown = computed(() => this.typed() ?? formatAmount(this.value(), !!this.field().unit));
  protected readonly problem = computed(() => (this.field().unit ? 'Bitte eine ganze Zahl eintragen.' : this.field().signed ? 'Bitte so eintragen: 1.234,56' : 'Bitte ohne Minuszeichen eintragen, z. B. 1.234,56'));

  protected commit(text: string): void {
    const value = parseAmount(text);
    const bad = value === undefined || (value !== null && ((value < 0 && !this.field().signed) || (!!this.field().unit && !Number.isInteger(value))));
    this.typed.set(bad ? text : null);
    if (!bad) this.changed.emit(value);
  }
}
