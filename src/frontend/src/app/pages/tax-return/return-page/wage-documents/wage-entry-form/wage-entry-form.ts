import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { WageEntry, WageEntryEdit, WageFigures } from '../../../../../core/api/models';
import { InputKey, MONTHS, WAGE_FIELDS, wageField } from '../../../catalog';
import { AmountField } from '../../amount-field/amount-field';

/** Beträge eines Lohnbelegs vergleichen, berichtigen oder bei einem nicht lesbaren Beleg selbst eintragen. */
@Component({
  selector: 'ks-wage-entry-form',
  imports: [MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatSelectModule, AmountField],
  templateUrl: './wage-entry-form.html',
  styleUrl: './wage-entry-form.scss',
})
export class WageEntryForm {
  readonly entries = input.required<WageEntry[]>();
  readonly year = input.required<number>();
  readonly busy = input(false);
  readonly save = output<WageEntryEdit[]>();

  protected readonly months = MONTHS;
  protected readonly fields = WAGE_FIELDS;
  protected readonly unread = computed(() => this.entries().length === 0);
  private readonly read = computed<WageEntryEdit[]>(() =>
    this.unread() ? [{ kind: 'Payslip', year: this.year(), fromMonth: 1, toMonth: 1, figures: {}, yearFigures: null }]
      : this.entries().map((e) => ({ kind: e.kind, year: e.year, fromMonth: e.fromMonth, toMonth: e.toMonth, figures: e.figures, yearFigures: e.yearFigures })),
  { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) });
  /** Speichert die Steuererklärung nebenher, kommen dieselben Beträge noch einmal; Begonnenes bleibt dann stehen. */
  protected readonly drafts = linkedSignal<WageEntryEdit[]>(() => this.read());
  protected readonly ready = computed(() => this.drafts().every((d) => d.figures.GrossWage !== undefined));

  protected value(figures: WageFigures | null, key: InputKey): number | null {
    return figures?.[wageField(key)] ?? null;
  }

  protected set(index: number, part: 'figures' | 'yearFigures', key: InputKey, value: number | null): void {
    this.patch(index, (d) => {
      const figures = { ...d[part] };
      if (value === null) delete figures[wageField(key)];
      else figures[wageField(key)] = value;
      return { ...d, [part]: figures };
    });
  }

  protected kind(index: number, kind: WageEntryEdit['kind']): void {
    this.patch(index, (d) => (kind === 'Certificate' ? { ...d, kind, fromMonth: 1, toMonth: 12, yearFigures: null } : { ...d, kind, toMonth: d.fromMonth }));
  }

  protected from(index: number, month: number): void {
    this.patch(index, (d) => ({ ...d, fromMonth: month, toMonth: d.kind === 'Payslip' ? month : Math.max(month, d.toMonth) }));
  }

  protected to(index: number, month: number): void {
    this.patch(index, (d) => ({ ...d, toMonth: month, fromMonth: Math.min(month, d.fromMonth) }));
  }

  private patch(index: number, change: (d: WageEntryEdit) => WageEntryEdit): void {
    this.drafts.update((all) => all.map((d, i) => (i === index ? change(d) : d)));
  }
}
