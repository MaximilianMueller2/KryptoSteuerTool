import { Component, computed, inject, input, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../../core/api/ks-api';
import { ReviewItem } from '../../../../../core/api/models';

/** Euro-Kurs für genau eine Buchung eintragen: Coin und Zeitpunkt stehen fest, es fehlt nur die Zahl. */
@Component({
  selector: 'ks-missing-price',
  imports: [Alert, DecimalPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './missing-price.html',
  styleUrl: './missing-price.scss',
})
export class MissingPrice {
  private readonly api = inject(KsApi);

  readonly item = input.required<ReviewItem>();
  readonly saved = output<void>();

  protected readonly price = signal('');
  protected readonly source = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Gelesener Kurs; steht unter dem Feld, damit ein Punkt nicht unbemerkt als Tausendertrennung zählt. */
  protected readonly value = computed(() => parsePrice(this.price()) || null);

  protected save(): void {
    const eurPrice = this.value();
    const { symbol, atUtc } = this.item();
    if (!eurPrice || !symbol || !atUtc) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.setManualPrice({ symbol, at: new Date(atUtc).toISOString(), eurPrice, source: this.source().trim() || null }).subscribe({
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

/** Kurse in deutscher Schreibweise mit beliebig vielen Nachkommastellen („0,00001234“, „1.234,5“); auch „120.55“. „1.234“ sind tausend. */
export function parsePrice(text: string): number | null {
  const t = text.replace(/[\s€]/g, '');
  if (/^(\d+|\d{1,3}(\.\d{3})+),\d+$/.test(t)) return Number(t.replace(/\./g, '').replace(',', '.'));
  if (/^[1-9]\d{0,2}(\.\d{3})+$/.test(t)) return Number(t.replace(/\./g, ''));
  return /^\d+(\.\d+)?$/.test(t) ? Number(t) : null;
}
