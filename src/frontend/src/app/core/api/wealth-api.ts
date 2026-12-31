import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Share } from './market-api';
import { AccountType } from './models';

export type WealthClass = 'Crypto' | 'Securities' | 'Cash' | 'RealEstate' | 'Metals' | 'Other' | 'Debt';

export type Metal = 'Gold' | 'Silver' | 'Platinum' | 'Palladium';
/** `fineness`: Feingehalt in Tausendsteln, 999,9 bei Barren. */
export interface MetalWeight { kind: Metal; weight: number; unit: 'Gram' | 'Ounce'; fineness: number }
/** Kredit mit fester Monatsrate; `rate`: Sollzins in Prozent im Jahr. */
export interface Loan { rate: number; payment: number }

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
  /** `Estimated`: Sparplan, der laut Bank seit dem letzten Export gelaufen sein dürfte, mit dem gezahlten Betrag. `OpenFutures`: Gewinn oder Verlust offener Futures, den die Börse erst beim Schließen bucht. */
  basis: 'Exchange' | 'Bookings' | 'Manual' | 'OpenFutures' | 'Estimated';
  uncertain: boolean;
  assetId: string | null;
  possessionId: string | null;
  /** Coin, dessen aktueller Kurs den Wert bestimmt, auch bei Fonds auf einen Coin. */
  coin: string | null;
  /** So viele Coins ist eine Einheit wert: 1 bei Coins, geschätzt bei Fonds. */
  coinPerUnit: number | null;
  /** Edelmetall nach Gewicht: Der Wert folgt dem Kurs, `priceEur` gilt je Gramm Feinmetall. */
  metal?: MetalWeight | null;
  /** Kredit mit Rate: `valueEur` ist die Restschuld heute laut Tilgungsplan. */
  loan?: (Loan & { paidOffOn: string; interestLeft: number }) | null;
}

export interface WealthGroupView { class: WealthClass; valueEur: number; positions: WealthPosition[]; withoutValue: string[] }
/** `values` und `gain` je Tag; `gain` fehlt bei Bereichen ohne Buchungen. */
export interface WealthClassHistory { class: WealthClass; values: (number | null)[]; gain: number[] | null }
export interface WealthHistoryView { start: string; classes: WealthClassHistory[]; withoutPrice: string[]; incomplete: boolean; /** Frühere Kurse sind noch unterwegs. */ refreshing?: boolean }
export interface CashHint { accountId: string; account: string }

/** Woher der Stand eines Kontos kommt; `CashLive`: das Guthaben vom Anbieter, der Rest aus Buchungen. */
export interface WealthPlace { accountId: string; account: string; platform: string; type: AccountType; source: 'Live' | 'Stored' | 'Bookings' | 'CashLive'; atUtc: string | null; lastBookingUtc: string | null }

/** Bewegungen seit dem letzten Export, die noch niemand erklärt; `amountEur` negativ: es ging mehr ab als ein. */
export interface OpenMoves { accountId: string; account: string; count: number; amountEur: number; since: string }

/** Offene Futures-Position, wie die Börse sie nennt; `margin` und `result` in `coin`. */
export interface OpenPosition { market: string; long: boolean; coin: string; size: number | null; margin: number | null; marginEur: number | null; leverage: number | null; entryPrice: number | null; markPrice: number | null; result: number | null; resultEur: number | null }
/** `positions` ist `null`, wenn sie unbekannt sind; das heißt nicht, dass nichts offen ist. */
export interface FuturesAccount { accountId: string; account: string; connected: boolean; positions: OpenPosition[] | null }

export interface WealthView {
  atUtc: string;
  totalEur: number;
  groups: WealthGroupView[];
  cashHints: CashHint[];
  problems: string[];
  /** Alle Konten, auch leere. */
  places?: WealthPlace[];
  openMoves?: OpenMoves[];
  /** Offene Futures je Konto, auch Konten, deren Positionen die App nicht kennt. */
  futures?: FuturesAccount[];
  /** Kontostände oder Kurse sind noch unterwegs. */
  refreshing?: boolean;
}

/** Warum sich eine Position nicht in Firmen zerlegen lässt. */
export type DepotGap = 'NoPrice' | 'Metal' | 'Coin' | 'Bond' | 'UnknownIndex' | 'NoFile' | 'Derivative';
export interface DepotVia { name: string; valueEur: number }
/** `weight`: Anteil am aufgeschlüsselten Teil in Prozent; `via`: über welche Positionen; `id`: Adresse im Aktien-Check. */
export interface DepotFirm { id: string | null; name: string; country: string; sector: string; valueEur: number; weight: number; via: DepotVia[] }
export interface DepotFund { name: string; index: string; exact: boolean; day: string }
/** Was über alle Wertpapiere zusammen im Depot steckt. `effective`: so viele gleich große Firmen wären genauso gestreut. */
export interface DepotView {
  valueEur: number; analysedEur: number; count: number; effective: number; firms: DepotFirm[]; countries: Share[]; sectors: Share[];
  world: { effective: number; countries: Share[]; sectors: Share[] } | null;
  overlaps: { first: string; second: string; percent: number }[]; funds: DepotFund[]; others: { name: string; valueEur: number | null; why: DepotGap }[];
}

/** Geldfluss eines Monats in Euro; `month` ist sein erster Tag. `taxes` ist negativ, wenn mehr erstattet als einbehalten wurde. */
export interface CashFlowMonth { month: string; income: number; spending: number; dividends: number; interest: number; rewards: number; fees: number; taxes: number; paidIn: number; paidOut: number }
/** `bankSince`: erster bekannter Bankumsatz; `withoutValue`: Buchungen ohne Kurs, sie zählen nicht mit. */
export interface CashFlowView { months: CashFlowMonth[]; bankSince: string | null; hasCards: boolean; withoutValue: number; refreshing?: boolean }

export interface PossessionValue { name: string; class: WealthClass; valueEur: number; valuedOn: string | null; accountId: string | null; metal?: MetalWeight; loan?: Loan }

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

  /** Einnahmen, Ausgaben, Erträge und Kosten je Monat; `null` ohne Buchungen. */
  cashFlow(): Observable<CashFlowView | null> {
    return this.http.get<CashFlowView | null>('/api/wealth/cash-flow');
  }

  /** Blick durch die Fonds; `null` ohne Wertpapiere. */
  depot(): Observable<DepotView | null> {
    return this.http.get<DepotView | null>('/api/wealth/depot');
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
