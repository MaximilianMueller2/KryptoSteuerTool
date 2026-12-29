import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Loan, Metal, MetalWeight, PossessionValue, WealthClass } from '../../../core/api/wealth-api';
import { parseAmount } from '../amount';
import { METALS, WEALTH_CLASSES, classInfo } from '../wealth-classes';

const text = (value: number | undefined, digits = 2) => value?.toLocaleString('de-DE', { maximumFractionDigits: digits }) ?? '';

/** Formular für einen eigenen Eintrag: Bereich, Name und Wert. Der Wert gilt ab heute. Edelmetall geht auch nach Gewicht, ein Kredit mit Rate; beides rechnet dann von selbst weiter. */
@Component({
  selector: 'ks-possession-form',
  imports: [FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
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
  protected readonly amount = linkedSignal(() => text(this.initial().valueEur));
  protected readonly info = computed(() => (this.picked() ? classInfo(this.picked()!) : null));
  private readonly value = computed(() => parseAmount(this.amount()));
  protected readonly invalidAmount = computed(() => this.amount().trim() !== '' && this.value() === null);

  protected readonly metals = METALS;
  /** Neues Edelmetall nach Gewicht; ein Eintrag mit festem Wert behält ihn, bis man umschaltet. */
  protected readonly byWeight = linkedSignal(() => !!this.initial().metal || !this.existing());
  protected readonly weighed = computed(() => this.picked() === 'Metals' && this.byWeight());
  protected readonly metal = linkedSignal<Metal>(() => this.initial().metal?.kind ?? 'Gold');
  protected readonly unit = linkedSignal<MetalWeight['unit']>(() => this.initial().metal?.unit ?? 'Gram');
  protected readonly weight = linkedSignal(() => text(this.initial().metal?.weight, 6));
  private readonly ownFineness = linkedSignal<string | null>(() => (this.initial().metal ? text(this.initial().metal!.fineness) : null));
  protected readonly fineness = computed(() => this.ownFineness() ?? text(METALS.find((m) => m.id === this.metal())!.fineness));
  private readonly weightValue = computed<MetalWeight | null>(() => {
    const [weight, fineness] = [parseAmount(this.weight()), parseAmount(this.fineness())];
    return weight && fineness && fineness <= 1000 ? { kind: this.metal(), weight, unit: this.unit(), fineness } : null;
  });

  protected readonly rate = linkedSignal(() => text(this.initial().loan?.rate, 4));
  protected readonly payment = linkedSignal(() => text(this.initial().loan?.payment));
  /** `null`: ohne Rate; `undefined`: noch unvollständig. */
  private readonly loan = computed<Loan | null | undefined>(() => {
    if (this.picked() !== 'Debt' || (!this.rate().trim() && !this.payment().trim())) return null;
    const [rate, payment] = [parseAmount(this.rate()), parseAmount(this.payment())];
    return rate === null || !payment ? undefined : { rate, payment };
  });
  /** Dann würde die Schuld nie kleiner. */
  protected readonly tooSmall = computed(() => !!this.loan() && this.value() !== null && (this.value()! * this.loan()!.rate) / 1200 >= this.loan()!.payment);

  protected readonly valid = computed(() => !!this.picked() && !!this.name().trim()
    && (this.weighed() ? this.weightValue() !== null : this.value() !== null && this.loan() !== undefined && !this.tooSmall()));

  protected setFineness(value: string): void {
    this.ownFineness.set(value);
  }

  protected submit(): void {
    if (!this.valid() || this.busy()) return;
    this.saved.emit({
      name: this.name().trim(), class: this.picked()!, valueEur: this.weighed() ? 0 : this.value()!, valuedOn: null, accountId: this.initial().accountId ?? null,
      ...(this.weighed() ? { metal: this.weightValue()! } : {}), ...(this.loan() ? { loan: this.loan()! } : {}),
    });
  }
}
