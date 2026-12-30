import { Component, computed, inject, input, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../../core/api/ks-api';
import { parsePrice } from '../missing-price/missing-price';

/** Eigene Angaben zum Kauf eines Anfangsbestands: Datum, Betrag oder beides. */
@Component({
  selector: 'ks-opening-form',
  imports: [Alert, DecimalPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './opening-form.html',
  styleUrl: './opening-form.scss',
})
export class OpeningForm {
  private readonly api = inject(KsApi);

  readonly accountId = input.required<string>();
  readonly assetId = input.required<string>();
  /** Ab diesem Zeitpunkt ist der Bestand belegt; gekauft wurde er spätestens an diesem Tag. */
  readonly heldAt = input.required<string>();
  readonly saved = output<void>();

  protected readonly date = signal('');
  protected readonly cost = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly heldOn = computed(() => new Date(this.heldAt()).toLocaleDateString('sv-SE', { timeZone: 'Europe/Berlin' }));
  protected readonly value = computed(() => parsePrice(this.cost()) || null);
  /** Ein unlesbarer Betrag darf nicht stillschweigend wegfallen. */
  protected readonly valid = computed(() => (this.cost().trim() ? this.value() !== null : !!this.date()));

  protected save(): void {
    if (!this.valid()) return;
    this.busy.set(true);
    this.error.set(null);
    const answer = { ...(this.date() ? { acquiredOn: this.date() } : {}), ...(this.value() ? { costEur: this.value()! } : {}) };
    this.api.decideOpening(this.accountId(), this.assetId(), this.heldAt(), answer).subscribe({
      next: () => {
        this.busy.set(false);
        this.saved.emit();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
