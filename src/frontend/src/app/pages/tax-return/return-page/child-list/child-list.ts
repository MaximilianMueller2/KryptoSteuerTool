import { Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ReturnChild } from '../../../../core/api/models';
import { BoxField, NumberField, PICKS, pickValue } from '../../catalog';
import { ProfileFieldBox } from '../../profile-field/profile-field';
import { adultIn, careCountsIn } from '../../child-age';
import { AmountField } from '../amount-field/amount-field';

/** Die Kinder einer Steuererklärung. Gefragt wird nur, was zum Alter passt: Betreuung bis 14, Ausbildung ab 18. */
@Component({
  selector: 'ks-child-list',
  imports: [MatButtonModule, MatIconModule, AmountField, ProfileFieldBox],
  templateUrl: './child-list.html',
  styleUrl: './child-list.scss',
})
export class ChildList {
  readonly children = input.required<ReturnChild[]>();
  readonly year = input.required<number>();
  readonly married = input(false);
  readonly changed = output<ReturnChild[]>();

  /** Wer noch kein Kind eingetragen hat, sieht gleich die leeren Felder. */
  protected readonly rows = computed(() => (this.children().length ? this.children() : [this.empty()])
    .map((child) => ({ child, adult: adultIn(child.birthDate, this.year()), care: careCountsIn(child.birthDate, this.year()) })));

  protected readonly main: BoxField[] = [
    { key: 'name', label: 'Vorname' },
    { key: 'birthDate', label: 'Geburtstag', type: 'date' },
    { key: 'taxId', label: 'Steuer-ID des Kindes', hint: '11 Ziffern' },
  ];
  protected readonly parent = computed<BoxField>(() => ({
    key: 'otherParent', label: 'Anderer Elternteil', type: 'select',
    options: [...(this.married() || this.children().some((c) => c.otherParent === 'Spouse') ? [['Spouse', 'Mein Ehepartner'] as [string, string]] : []), ['Elsewhere', this.married() ? 'Jemand anderes' : 'Es gibt einen anderen Elternteil'], ['None', 'Verstorben oder unbekannt']],
  }));
  protected readonly training: NumberField = { key: 'trainingMonths', label: 'In Schule, Ausbildung, Studium', hint: 'Monate im Jahr, ab 18', unit: 'Monate' };
  protected readonly away: NumberField = { key: 'awayMonths', label: 'Davon mit eigener Wohnung', hint: 'Zum Beispiel am Studienort', unit: 'Monate' };
  protected readonly childcare: NumberField = { key: 'childcare', label: 'Betreuung', hint: 'Kita, Hort, Tageseltern, ohne Essen' };
  protected readonly school: NumberField = { key: 'schoolFees', label: 'Schulgeld', hint: 'Privatschule, ohne Essen' };
  protected readonly grade = PICKS.disabilityGrade;
  protected readonly mark = PICKS.disabilityMark;
  protected readonly pickValue = pickValue;

  protected set(index: number, values: Partial<ReturnChild>): void {
    this.changed.emit(this.rows().map((r, i) => (i === index ? { ...r.child, ...values } : r.child)));
  }

  protected setText(index: number, key: string, value: string | null): void {
    // Beim Tippen meldet das Datumsfeld auch halbe Jahre wie 0002; die gehen nicht ans Speichern.
    if (key === 'birthDate' && value && value < '1930') return;
    this.set(index, { [key]: value || null });
  }

  protected add(): void {
    this.changed.emit([...this.rows().map((r) => r.child), this.empty()]);
  }

  protected remove(index: number): void {
    this.changed.emit(this.children().filter((_, i) => i !== index));
  }

  private empty(): ReturnChild {
    return { otherParent: this.married() ? 'Spouse' : 'Elsewhere' };
  }
}
