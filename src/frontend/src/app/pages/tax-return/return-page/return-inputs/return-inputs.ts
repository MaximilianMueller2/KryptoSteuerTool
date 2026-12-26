import { Component, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { ReturnInputs } from '../../../../core/api/models';
import { InputGroup, InputKey } from '../../catalog';
import { AmountField } from '../amount-field/amount-field';

/** Angaben je Bereich, aufklappbar; jede Änderung geht einzeln an die Seite, die sie speichert. */
@Component({
  selector: 'ks-return-inputs',
  imports: [MatIconModule, MatSlideToggleModule, AmountField],
  templateUrl: './return-inputs.html',
  styleUrl: './return-inputs.scss',
})
export class ReturnInputsForm {
  readonly groups = input.required<InputGroup[]>();
  readonly values = input.required<ReturnInputs>();
  readonly changed = output<Partial<ReturnInputs>>();

  protected set(key: InputKey, value: number | null): void {
    this.changed.emit({ [key]: value });
  }

  /** Wie viele Felder der Gruppe ausgefüllt sind (sichtbar, auch wenn sie zugeklappt ist). */
  protected filled(g: InputGroup): number {
    const values = this.values();
    return g.fields.filter((f) => values[f.key] !== null && values[f.key] !== undefined).length;
  }
}
