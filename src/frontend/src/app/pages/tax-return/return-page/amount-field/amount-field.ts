import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { NumberField } from '../../catalog';
import { formatAmount, parseAmount } from '../../money';

/** Zahlenfeld für Euro, Tage oder Kilometer; nimmt Beträge an, wie sie auf Bescheinigungen stehen (1.234,56). */
@Component({
  selector: 'ks-amount-field',
  imports: [MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './amount-field.html',
  styleUrl: './amount-field.scss',
})
export class AmountField {
  readonly field = input.required<NumberField>();
  readonly value = input<number | null | undefined>(null);
  /** Betrag aus einem Beleg; gilt, solange nichts Eigenes eingetragen ist. */
  readonly found = input<number | null | undefined>(null);
  readonly prefix = input('in-');
  readonly changed = output<number | null>();

  private readonly typed = signal<string | null>(null);
  protected readonly invalid = computed(() => this.typed() !== null);
  protected readonly own = computed(() => this.value() ?? null);
  protected readonly fromDocument = computed(() => this.own() === null && (this.found() ?? null) !== null);
  protected readonly differs = computed(() => this.own() !== null && (this.found() ?? null) !== null && this.own() !== this.found());
  protected readonly shown = computed(() => this.typed() ?? this.format(this.own() ?? this.found()));
  protected readonly hint = computed(() => {
    if (this.invalid()) return this.field().unit === 'Jahr' ? 'Bitte vier Ziffern eintragen, z. B. 2019.' : this.field().unit === 'Monate' ? 'Bitte eine Zahl bis 12 eintragen.' : this.field().unit ? 'Bitte eine ganze Zahl eintragen.' : this.field().signed ? 'Bitte so eintragen: 1.234,56' : 'Bitte ohne Minuszeichen eintragen, z. B. 1.234,56';
    if (this.fromDocument()) return 'Aus deinen Belegen';
    return this.differs() ? `Laut Beleg ${this.format(this.found())} €` : this.field().hint;
  });

  private format(value: number | null | undefined): string {
    // Eine Jahreszahl hat keinen Tausenderpunkt.
    return this.field().unit === 'Jahr' ? String(value ?? '') : formatAmount(value, !!this.field().unit);
  }

  private inRange(value: number): boolean {
    const unit = this.field().unit;
    return unit === 'Jahr' ? value >= 1950 && value <= 2100 : unit !== 'Monate' || value <= 12;
  }

  protected commit(box: HTMLInputElement): void {
    let value = parseAmount(box.value);
    const bad = value === undefined || (value !== null && ((value < 0 && !this.field().signed) || (!!this.field().unit && !Number.isInteger(value)) || !this.inRange(value)));
    this.typed.set(bad ? box.value : null);
    if (bad) return;
    // Wie im Beleg oder geleert: Der Betrag aus dem Beleg gilt wieder und steht auch wieder im Feld.
    if (value === (this.found() ?? null)) value = null;
    if (value === null) box.value = this.format(this.found());
    this.changed.emit(value ?? null);
  }
}
