import { Component, computed, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { LimitMeter } from '../../../core/charts/limit-meter/limit-meter';
import { AccountBreakdown, NonCryptoRow, TaxRunRequest, YearSummary } from '../../../core/api/models';

export interface SummaryData {
  year: number;
  label: string;
  taxpayerName: string | null;
  request: TaxRunRequest;
  summary: YearSummary;
  byAccount: AccountBreakdown[];
  findings: number;
  isDraft: boolean;
  /** Buchungen ohne Krypto-Bezug, getrennt aufgeführt (nur in der Vorschau). */
  nonCrypto?: NonCryptoRow[] | null;
}

/** Ergebnis und Angaben eines Krypto-Reports: zuerst die Zahlen für die Steuererklärung, dann die Aufteilung je Konto. */
@Component({
  selector: 'ks-tax-summary',
  imports: [DecimalPipe, LimitMeter, MatButtonModule, MatIconModule],
  templateUrl: './tax-summary.html',
  styleUrl: './tax-summary.scss',
})
export class TaxSummary {
  readonly data = input.required<SummaryData>();
  /** Ob das Banner mit dem Stand (vorläufig oder vollständig) gezeigt wird. */
  readonly status = input(true);
  readonly toReview = output<void>();

  /** Nur Angaben, die gemacht wurden; Nullen und „nicht angewendet“ lenken ab. */
  protected readonly inputs = computed(() => {
    const { request, taxpayerName } = this.data();
    const euro = (v: number) => v.toLocaleString('de-DE', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' €';
    return [
      { label: 'Name', value: taxpayerName },
      { label: 'Verluste aus Vorjahren', value: request.lossCarryForwardInEur ? euro(request.lossCarryForwardInEur) : null },
      { label: 'Andere private Verkäufe', value: request.otherPrivateSalesGainEur ? euro(request.otherPrivateSalesGainEur) : null },
      { label: 'Kosten für Staking und Co.', value: request.section22ExpensesEur ? euro(request.section22ExpensesEur) : null },
      { label: 'Gesetzentwurf ab 2027', value: request.applyReform2027 ? 'angewendet (Vorschau)' : null },
    ].filter((i): i is { label: string; value: string } => !!i.value);
  });

  protected readonly totals = computed(() => {
    const rows = this.data().byAccount;
    return {
      disposals: rows.reduce((s, r) => s + r.disposals, 0),
      s23: rows.reduce((s, r) => s + r.section23NetEur, 0),
      income: rows.reduce((s, r) => s + r.incomeEur, 0),
      futures: rows.reduce((s, r) => s + r.futuresNetEur, 0),
    };
  });
}
