import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { ReturnInputs, WageView } from '../../../../core/api/models';
import { FlagKey, InputField, InputGroup, InputKey, PICKS, PickKey, pickValue, wageField } from '../../catalog';
import { ProfileFieldBox } from '../../profile-field/profile-field';
import { AmountField } from '../amount-field/amount-field';
import { ChildList } from '../child-list/child-list';

const isWage = (g: InputGroup): boolean => g.fields[0]?.key === 'grossWage';

/** Angaben je Bereich, aufklappbar; jede Änderung geht einzeln an die Seite, die sie speichert. Offen ist die erste, die der Nutzer selbst ausfüllen muss. */
@Component({
  selector: 'ks-return-inputs',
  imports: [MatIconModule, MatSlideToggleModule, AmountField, ChildList, ProfileFieldBox],
  templateUrl: './return-inputs.html',
  styleUrl: './return-inputs.scss',
})
export class ReturnInputsForm {
  readonly groups = input.required<InputGroup[]>();
  readonly values = input.required<ReturnInputs>();
  readonly wages = input<WageView | null>(null);
  readonly year = input.required<number>();
  readonly married = input(false);
  readonly changed = output<Partial<ReturnInputs>>();

  /** Der Lohn kommt aus den Belegen; seine Gruppe ist nur offen, wenn darin etwas nicht erkannt wurde. */
  protected readonly open = computed(() => this.groups().find((g) => !isWage(g) || this.wages()?.unrecognised.length)?.title);

  /** Betrag aus den Lohnbelegen; nur die Lohnfelder haben einen. */
  protected found(f: InputField): number | null {
    const value = this.wages()?.values[wageField(f.key)];
    return value === undefined ? null : Math.max(0, value);
  }

  protected set(key: InputKey, value: number | null): void {
    this.changed.emit({ [key]: value });
  }

  protected readonly pickField = (key: PickKey) => PICKS[key];

  protected setPick(key: PickKey, value: string | null): void {
    this.changed.emit({ [key]: pickValue(key, value) });
  }

  protected setFlag(key: FlagKey, value: boolean): void {
    this.changed.emit({ [key]: value });
  }

  /** Wie viele Felder der Gruppe ausgefüllt sind (sichtbar, auch wenn sie zugeklappt ist). */
  protected filled(g: InputGroup): number {
    const values = this.values();
    // Eine 0 aus dem Beleg zählt nur beim Lohn selbst, nicht bei den seltenen Beträgen.
    const wage = isWage(g);
    return g.fields.filter((f) => (values[f.key] ?? (wage ? this.found(f) : this.found(f) || null)) !== null).length
      + (g.picks ?? []).filter((k) => (values[k] ?? 'None') !== 'None').length + (g.flags ?? []).filter((f) => values[f.key]).length + (g.children ? (values.children ?? []).length : 0);
  }
}
