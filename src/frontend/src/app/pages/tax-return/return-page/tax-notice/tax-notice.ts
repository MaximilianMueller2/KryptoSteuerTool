import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Alert } from '../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { ChoiceOption, ChoicePicker } from '../../../../core/choice/choice';
import { AssessmentNotice, Receipt, TaxReturnView } from '../../../../core/api/models';
import { germanDay } from '../../../../core/dates';
import { BoxField, NumberField } from '../../catalog';
import { ProfileFieldBox } from '../../profile-field/profile-field';
import { AmountField } from '../amount-field/amount-field';
import { ReceiptBox } from '../receipt-box/receipt-box';

type NoticeKey = 'taxableIncome' | 'incomeTax' | 'solidarity' | 'churchTax';
const FIELDS: (NumberField & { key: NoticeKey })[] = [
  { key: 'incomeTax', label: 'Einkommensteuer', hint: 'Zeile „Festgesetzt werden“' },
  { key: 'solidarity', label: 'Solidaritätszuschlag' },
  { key: 'churchTax', label: 'Kirchensteuer' },
  { key: 'taxableIncome', label: 'Zu versteuerndes Einkommen', hint: 'Weiter hinten, unter „Berechnung“' },
];

/** Steuerbescheid abschreiben und mit den eigenen Zahlen bei der Abgabe vergleichen. Bewertet nichts und rät zu nichts. */
@Component({
  selector: 'ks-tax-notice',
  imports: [Alert, ChoicePicker, DecimalPipe, MatButtonModule, MatIconModule, AmountField, ProfileFieldBox, ReceiptBox],
  templateUrl: './tax-notice.html',
  styleUrl: './tax-notice.scss',
})
export class TaxNotice {
  private readonly api = inject(KsApi);

  readonly view = input.required<TaxReturnView>();
  readonly receipts = input.required<Receipt[]>();
  readonly updated = output<TaxReturnView>();
  readonly receiptsChange = output<Receipt[]>();

  protected readonly fields = FIELDS;
  protected readonly issued: BoxField = { key: 'issuedOn', label: 'Datum des Bescheids', type: 'date', hint: 'Steht oben auf der ersten Seite' };
  protected readonly editing = signal(false);
  protected readonly draft = signal<AssessmentNotice>({});
  /** Der Betrag steht ohne Vorzeichen im Feld, darüber die Auswahl. */
  protected readonly pays = signal(false);
  protected readonly results: ChoiceOption<'gets' | 'pays'>[] = [{ id: 'gets', label: 'Ich bekomme Geld zurück' }, { id: 'pays', label: 'Ich muss nachzahlen' }];
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly amountField = computed<NumberField>(() => ({ key: 'result', label: this.pays() ? 'Nachzahlung' : 'Erstattung', hint: 'Der Betrag, den du bekommst oder zahlst' }));
  protected readonly amount = computed(() => this.draft().result === null || this.draft().result === undefined ? null : Math.abs(this.draft().result!));
  protected readonly ready = computed(() => [...FIELDS.map((f) => this.draft()[f.key]), this.draft().result].some((v) => v !== null && v !== undefined));
  protected readonly day = germanDay;

  /** Als eigener Wert: Eine neu gerechnete Ansicht derselben Steuererklärung darf den Entwurf nicht schließen. */
  private readonly returnId = computed(() => this.view().id);

  constructor() {
    // Wechselt die Steuererklärung (andere Person eines Paares), gehört ein offener Entwurf nicht mehr dazu.
    effect(() => {
      this.returnId();
      untracked(() => this.editing.set(false));
    });
  }

  protected edit(): void {
    const saved = this.view().notice?.notice ?? {};
    this.draft.set({ ...saved });
    this.pays.set(saved.result === null || saved.result === undefined ? (this.view().estimate?.refund ?? 0) < 0 : saved.result < 0);
    this.editing.set(true);
  }

  protected set(values: AssessmentNotice): void {
    this.draft.update((d) => ({ ...d, ...values }));
  }

  protected setFigure(key: NoticeKey, value: number | null): void {
    this.set({ [key]: value });
  }

  protected setResult(value: number | null, pays = this.pays()): void {
    this.pays.set(pays);
    this.set({ result: value === null ? null : pays ? -Math.abs(value) : Math.abs(value) });
  }

  protected save(): void {
    this.run(this.api.saveNotice(this.view().id, this.draft()));
  }

  protected remove(): void {
    if (confirm('Die eingetragenen Zahlen des Steuerbescheids entfernen? Angehängte Dateien bleiben.')) this.run(this.api.deleteNotice(this.view().id));
  }

  private run(request: ReturnType<KsApi['deleteNotice']>): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (v) => {
        this.busy.set(false);
        this.editing.set(false);
        this.updated.emit(v);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
