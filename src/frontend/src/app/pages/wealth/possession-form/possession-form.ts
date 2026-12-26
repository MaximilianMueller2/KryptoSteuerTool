import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { PossessionValue, WealthClass } from '../../../core/api/wealth-api';
import { parseAmount } from '../amount';
import { WEALTH_CLASSES, classInfo } from '../wealth-classes';

/** Formular für einen eigenen Eintrag: Bereich, Name und Wert. Der Wert gilt ab heute. */
@Component({
  selector: 'ks-possession-form',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './possession-form.html',
  styleUrl: './possession-form.scss',
})
export class PossessionForm {
  readonly initial = input<Partial<PossessionValue>>({});
  readonly existing = input(false);
  readonly busy = input(false);
  readonly saved = output<PossessionValue>();
  readonly cancelled = output<void>();

  protected readonly classes = WEALTH_CLASSES;
  protected readonly picked = linkedSignal<WealthClass | null>(() => this.initial().class ?? null);
  protected readonly name = linkedSignal(() => this.initial().name ?? '');
  protected readonly amount = linkedSignal(() => this.initial().valueEur?.toLocaleString('de-DE', { maximumFractionDigits: 2 }) ?? '');
  protected readonly info = computed(() => (this.picked() ? classInfo(this.picked()!) : null));
  private readonly value = computed(() => parseAmount(this.amount()));
  protected readonly invalidAmount = computed(() => this.amount().trim() !== '' && this.value() === null);
  protected readonly valid = computed(() => !!this.picked() && !!this.name().trim() && this.value() !== null);

  protected submit(): void {
    if (!this.valid() || this.busy()) return;
    this.saved.emit({ name: this.name().trim(), class: this.picked()!, valueEur: this.value()!, valuedOn: null, accountId: this.initial().accountId ?? null });
  }
}
