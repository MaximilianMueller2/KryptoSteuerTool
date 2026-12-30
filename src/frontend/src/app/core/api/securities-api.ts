import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type SecurityKind = 'Stock' | 'EquityFund' | 'MixedFund' | 'PropertyFund' | 'ForeignPropertyFund' | 'OtherFund' | 'Note' | 'Derivative' | 'DeliveryNote';
export type SecurityAction = 'Split' | 'Allotment' | 'Income' | 'Exchange' | 'FromOwnAccount' | 'Redemption' | 'Worthless' | 'GivenAway' | 'NoEffect';
export type SecurityQuestionType = 'Kind' | 'Action' | 'Booking' | 'Purchase' | 'FundPrice' | 'OldFund';

/** Erträge einer Fondsart vor Teilfreistellung; `taxable` danach. */
export interface FundYear { kind: SecurityKind; distributions: number; advance: number; gains: number; losses: number; total: number; taxable: number }
/** Ein Depot im Jahr; Verluste positiv. `income`: nach Verlusten und Teilfreistellung, vor dem Sparer-Pauschbetrag; `privateSales`: § 23, nicht darin enthalten; `unknown`: Verkäufe ohne bekannten Gewinn. */
export interface SecurityYearValues {
  dividends: number; interest: number; stockGains: number; stockLosses: number; otherGains: number; otherLosses: number; funds: FundYear[]; privateSales: number;
  taxWithheld: number; taxRefunded: number; unknown: number; stockLossIn: number; otherLossIn: number; income: number; stockGainsWithin: number; otherLossOut: number; stockLossOut: number;
}
/** `withholdsTax`: Der Broker führt deutsche Steuer ab; `bonusEur`: Prämien in Euro, nicht mitgezählt. */
export interface SecurityDepot { accountId: string; account: string; withholdsTax: boolean; values: SecurityYearValues; flatTaxEur: number; bonusEur: number }
/** `quantity` mit Vorzeichen: negativ heißt ausgebucht. `options`: mögliche Antworten, die wahrscheinlichste zuerst. */
export interface SecurityQuestion {
  type: SecurityQuestionType; accountId: string | null; assetId: string | null; transactionId: string | null; on: string | null; year: number | null; quantity: number | null; amountEur: number | null; event: string | null;
  options: SecurityAction[];
}
/** `needed`: ohne Antwort fehlt etwas in der Steuererklärung. */
export interface SecurityQuestionView { question: SecurityQuestion; needed: boolean; account: string | null; paper: string | null }
export interface SecuritySale {
  bookingId: string; account: string; assetId: string; paper: string; isin: string | null; kind: SecurityKind; acquiredOn: string | null; disposedOn: string; quantity: number; proceedsEur: number; feeEur: number;
  costEur: number | null; advanceEur: number; gainEur: number | null; taxFree: boolean; advanceMissing: boolean; gap: 'MissingPurchase' | 'FundBefore2018' | null;
}
export interface SecurityIncome { account: string; paper: string | null; isin: string | null; kind: SecurityKind | null; on: string; type: 'Distribution' | 'Interest' | 'Advance'; amountEur: number }
/** `kindSource`: selbst angegeben, am Namen erkannt oder offen. */
export interface SecurityPaper { id: string; isin: string | null; name: string; class: 'Stock' | 'Etf' | 'Etn' | 'Derivative'; kind: SecurityKind; kindSource: 'Stated' | 'Named' | 'Unknown' }
export interface SettledAction { transactionId: string; accountId: string; assetId: string; on: string; quantity: number | null; event: string; action: SecurityAction; amountEur: number | null; stated: boolean; /** Bestätigter Kauf oder Verkauf. */ trade: boolean }
export interface StatedPurchase { on: string; quantity: number; costEur: number }
export interface SecurityValue {
  kind?: SecurityKind; action?: SecurityAction; amountEur?: number; quantity?: number; otherAssetId?: string; otherAccountId?: string; start?: number; end?: number; purchases?: StatedPurchase[];
}
export interface SecurityGiven { type: SecurityQuestionType; accountId: string | null; assetId: string; year: number | null; account: string | null; paper: string; value: SecurityValue }
export interface SecurityYear {
  year: number; years: number[]; accounts: SecurityDepot[]; questions: SecurityQuestionView[]; sales: SecuritySale[]; incomes: SecurityIncome[]; papers: SecurityPaper[];
  actions: { action: SettledAction; account: string; paper: string }[]; given: SecurityGiven[];
  /** Verlust bei einem Broker, Steuer bei einem anderen. */ lossOffsetOpen: boolean;
}
/** `value: null` nimmt eine Angabe zurück. */
export interface SecurityAnswer { type: SecurityQuestionType; assetId?: string | null; accountId?: string | null; transactionId?: string | null; year?: number | null; value: SecurityValue | null }

/** Aktien, Fonds und andere Wertpapiere eines Steuerjahres. */
@Injectable({ providedIn: 'root' })
export class SecuritiesApi {
  private readonly http = inject(HttpClient);

  year(year: number | null): Observable<SecurityYear> {
    return this.http.get<SecurityYear>('/api/tax/securities', year === null ? {} : { params: { year } });
  }

  answer(answer: SecurityAnswer): Observable<void> {
    return this.http.put<void>('/api/tax/securities/answers', answer);
  }

  static csvUrl(year: number): string {
    return `/api/tax/securities/csv?year=${year}`;
  }
}
