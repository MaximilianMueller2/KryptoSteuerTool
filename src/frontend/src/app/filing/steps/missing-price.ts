import { Component, computed, inject, input, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../../api/ks-api';
import { ReviewItem } from '../../api/models';

/** Euro-Kurs für genau eine Buchung eintragen: Coin und Zeitpunkt stehen fest, es fehlt nur die Zahl. */
@Component({
  selector: 'ks-missing-price',
  imports: [DecimalPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <form class="row" (ngSubmit)="save()">
      <mat-form-field subscriptSizing="dynamic">
        <mat-label>Kurs für 1 {{ item().symbol }}</mat-label>
        <input matInput inputmode="decimal" name="eur" autocomplete="off" [ngModel]="price()" (ngModelChange)="price.set($event)" data-testid="eur" />
        <span matTextSuffix>€</span>
        @if (value(); as v) { <mat-hint data-testid="read-as">= {{ v | number: '1.2-10' }} €</mat-hint> }
      </mat-form-field>
      <mat-form-field subscriptSizing="dynamic">
        <mat-label i18n="@@price.source">Quelle, z. B. CoinGecko</mat-label>
        <input matInput name="source" autocomplete="off" [ngModel]="source()" (ngModelChange)="source.set($event)" data-testid="source" />
      </mat-form-field>
      <button matButton="filled" type="submit" [disabled]="busy() || !value()" data-testid="save-price" i18n="@@price.save">Speichern</button>
    </form>
    @if (error(); as e) { <p class="bad" role="alert" data-testid="price-error">{{ e }}</p> }
  `,
  styles: `
    mat-form-field { flex: 1 1 200px; max-width: 280px; }
    .bad { color: var(--mat-sys-error); margin: 8px 0 0; }
  `,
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
