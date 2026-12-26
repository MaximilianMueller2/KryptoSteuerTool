import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type WealthClass = 'Crypto' | 'Securities' | 'Cash' | 'RealEstate' | 'Metals' | 'Other' | 'Debt';

export interface WealthPosition {
  class: WealthClass;
  name: string;
  symbol: string | null;
  accountId: string | null;
  account: string | null;
  quantity: number | null;
  priceEur: number | null;
  /** `null`: kein Kurs bekannt. */
  valueEur: number | null;
  /** Tag des Werts, wenn er nicht von heute ist. */
  valuedOn: string | null;
  costEur: number | null;
  basis: 'Exchange' | 'Bookings' | 'Manual';
  uncertain: boolean;
  assetId: string | null;
  possessionId: string | null;
  /** Coin, dessen aktueller Kurs den Wert bestimmt, auch bei Fonds auf einen Coin. */
  coin: string | null;
  /** So viele Coins ist eine Einheit wert: 1 bei Coins, geschätzt bei Fonds. */
  coinPerUnit: number | null;
}

export interface WealthGroupView { class: WealthClass; valueEur: number; positions: WealthPosition[]; withoutValue: string[] }
/** `values` und `gain` je Tag; `gain` fehlt bei Bereichen ohne Buchungen. */
export interface WealthClassHistory { class: WealthClass; values: (number | null)[]; gain: number[] | null }
export interface WealthHistoryView { start: string; classes: WealthClassHistory[]; withoutPrice: string[]; incomplete: boolean }
export interface CashHint { accountId: string; account: string }

export interface WealthView {
  atUtc: string;
  totalEur: number;
  groups: WealthGroupView[];
  cashHints: CashHint[];
  problems: string[];
}

export interface PossessionValue { name: string; class: WealthClass; valueEur: number; valuedOn: string | null; accountId: string | null }

@Injectable({ providedIn: 'root' })
export class WealthApi {
  private readonly http = inject(HttpClient);

  view(): Observable<WealthView> {
    return this.http.get<WealthView>('/api/wealth');
  }

  /** Verlauf seit der ersten Buchung; der erste Aufruf holt frühere Kurse und dauert. `null`: noch nichts da. */
  history(): Observable<WealthHistoryView | null> {
    return this.http.get<WealthHistoryView | null>('/api/wealth/history');
  }

  /** Legt einen Eintrag an oder ändert den mit dieser `id`. */
  save(value: PossessionValue, id: string | null): Observable<unknown> {
    return id ? this.http.put(`/api/wealth/possessions/${id}`, value) : this.http.post('/api/wealth/possessions', value);
  }

  remove(id: string): Observable<unknown> {
    return this.http.delete(`/api/wealth/possessions/${id}`);
  }

  saveQuote(assetId: string, eurPrice: number): Observable<unknown> {
    return this.http.put(`/api/wealth/quotes/${assetId}`, { eurPrice });
  }
}
