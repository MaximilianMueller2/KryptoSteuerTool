import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type PaymentCategory =
  | 'Housing' | 'Groceries' | 'EatingOut' | 'Transport' | 'Travel' | 'Shopping' | 'Digital' | 'Leisure' | 'Health' | 'Insurance' | 'Education' | 'Government' | 'Cash' | 'Other' | 'Unknown' | 'Income' | 'Moved';
/** Woran die App die Kategorie erkannt hat; `ThisPayment` und `Merchant` sind eigene Angaben. */
export type CategoryBasis = 'None' | 'ThisPayment' | 'Merchant' | 'MerchantCode' | 'Name';

/** `amount` in Euro, negativ heißt bezahlt; `alike`: Zahlungen beim selben Händler. */
export interface Payment { id: string; accountId: string; day: string; amount: number; merchant: string | null; purpose: string | null; category: PaymentCategory; basis: CategoryBasis; alike: number }
/** `month` ist sein erster Tag; `spent` positiv, Erstattungen schon abgezogen. */
export interface SpendingMonth { month: string; spent: Partial<Record<PaymentCategory, number>>; income: number }
/** `knownUntil`: bis dahin fehlt keine Zahlung; `bankSince`: erster Umsatz eines verbundenen Bankkontos; `withoutValue`: Umsätze in fremder Währung, sie zählen nicht mit. */
export interface SpendingView {
  months: SpendingMonth[]; payments: Payment[]; knownUntil: string; bankSince: string | null; withoutValue: number;
  regular: RegularPayment[]; doubles: DoublePayment[]; /** Ausgeblendetes: `regular:…`, `raised:…`, `double:…`. */ dismissed: string[];
}

export type Rhythm = 'Weekly' | 'Monthly' | 'Quarterly' | 'HalfYearly' | 'Yearly';
/** Kommt in festem Abstand wieder. `amount` und `perYear` negativ heißt bezahlt; `fixed`: immer derselbe Betrag; `next`: voraussichtlich; `step`: letzte Preisänderung. */
export interface RegularPayment {
  id: string; merchant: string; category: PaymentCategory; rhythm: Rhythm; amount: number; perYear: number; fixed: boolean; count: number; first: string; last: string; next: string; ended: boolean;
  step: { from: number; to: number; since: string } | null;
}
export interface DoublePayment { id: string; merchant: string; amount: number; first: string; second: string }

/** Finanzplan: Ausgaben mit Kategorien. Nur Anzeige, geht nie in Steuer oder Report ein. */
@Injectable({ providedIn: 'root' })
export class FinanceApi {
  private readonly http = inject(HttpClient);

  /** `null` ohne Zahlungen. */
  spending(): Observable<SpendingView | null> {
    return this.http.get<SpendingView | null>('/api/finance/spending');
  }

  /** `all`: für alle Zahlungen bei diesem Händler, auch künftige; ohne Kategorie gilt wieder, was die App erkennt. */
  assign(paymentId: string, category: PaymentCategory | null, all: boolean): Observable<unknown> {
    return this.http.put('/api/finance/categories', { paymentId, category, all });
  }

  /** Blendet einen Hinweis dauerhaft aus oder zeigt ihn wieder. */
  dismiss(id: string, dismissed: boolean): Observable<unknown> {
    return this.http.put('/api/finance/dismissed', { id, dismissed });
  }
}
