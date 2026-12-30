import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { AiBlend } from './forecast-api';

export type CheckId = 'Growth' | 'Profit' | 'Price' | 'Solid' | 'Calm';
export type CheckGap = 'NoNumbers' | 'NoPrice' | 'NoPrices' | 'Loss' | 'Shares' | 'Bank' | 'NoRate';
export type CheckWarning = 'Accruals' | 'Dilution' | 'NegativeEquity';
/** Woran es liegt, wenn die Zahlen des Unternehmens fehlen. */
export type NumbersState = 'Ready' | 'Loading' | 'NoContact' | 'NotListed' | 'Unreachable';

/** `score`: Beitrag zur Skala von 0 bis 100; `null`, wenn der Wert nur dabeisteht. */
export interface CheckReading { id: string; value: number; score: number | null }
/** `position`: 0 (schwach, teuer, unruhig) bis 100 (stark, günstig, ruhig). */
export interface CheckQuestion { id: CheckId; position: number | null; missing: CheckGap | null; readings: CheckReading[] }

/** Zwölf Monate bis `end`; was nicht gemeldet ist, bleibt `null`. */
export interface CompanyPeriod {
  end: string; quarters: number; revenue: number | null; netIncome: number | null; operatingIncome: number | null; operatingCash: number | null; capex: number | null;
}
export interface CompanyNumbers { name: string; currency: string; shares: number | null; years: CompanyPeriod[]; latest: CompanyPeriod | null }

export interface CompanyCheck {
  questions: CheckQuestion[]; marketCapUsd: number | null;
  /** So stark müsste der freie Geldzufluss je Jahr wachsen, damit der Kurs passt; `pastPercent`: Umsatzwachstum zuletzt. */
  implied: { growthPercent: number; pastPercent: number | null } | null;
  warnings: CheckWarning[];
}

/** `weight`: Anteil am Weltindex in Prozent. */
export interface EquityCard { id: string; name: string; ticker: string; country: string; sector: string; weight: number | null; priceUsd: number | null; priceEur: number | null; day: string }
/** `hasContact`: Eine E-Mail-Adresse für die US-Börsenaufsicht ist hinterlegt. */
export interface SecStatus { hasContact: boolean; error: string | null }
export interface EquityList { items: EquityCard[]; total: number; sec: SecStatus }
/** Wo der Kurs nach einigen Tagen liegen kann, als Veränderung gegenüber heute in Prozent. */
export interface StockRange { days: number; p10: number; p25: number; p75: number; p90: number }
/** So oft traf dieselbe Rechnung früher: `outer` im 80-%-Bereich, `inner` im 50-%-Bereich. */
export interface StockRecord { days: number; outer: number; inner: number; periods: number }
export interface StockForecast { ranges: StockRange[]; records: StockRecord[]; stocks: number; measuredOn: string; through: string }
/** `offDays`: So weit lag dieselbe Schätzung an `checked` früheren Terminen höchstens daneben. `moves`: Kursbewegung in Prozent, jüngste zuerst. */
export interface ResultDates { last: string; next: string | null; from: string | null; until: string | null; offDays: number; checked: number; moves: { day: string; percent: number }[]; usualMove: number | null }
/** Käufe und Verkäufe der Unternehmensführung am Markt. `buys` ohne lange vorher geplante; `unpriced`: Preis fehlt in der Meldung; `skipped`: nicht gelesene Meldungen. */
export interface InsiderSummary {
  days: number; buyers: number; boughtUsd: number; sellers: number; soldUsd: number; plannedSoldUsd: number; unpriced: number; skipped: number;
  buys: { day: string; role: string; usd: number | null }[];
}
/** Woher die täglichen Bewegungen kamen, in Prozent; die drei Anteile ergeben 100. `beta`: So stark ging die Aktie mit, wenn sich der S&P 500 um 1 % bewegte. `market` bei einem Tag oder Zeitraum: So viel erklärt der Gesamtmarkt. `results`: kurz nach Geschäftszahlen. */
export interface StockInfluence {
  days: number; from: string; through: string; market: number; tech: number; own: number; beta: number;
  ownDays: { day: string; percent: number; market: number; results: boolean }[]; recent: { from: string; percent: number; market: number };
}
export interface EquitySheet {
  card: EquityCard; state: NumbersState; numbers: CompanyNumbers | null; check: CompanyCheck; cik: number | null; refreshing: boolean; sec: SecStatus;
  forecast: StockForecast | null; eventsState: NumbersState; results: ResultDates | null; insider: InsiderSummary | null; influence: StockInfluence | null;
  /** Ob eine Analyse der KI noch zählt; fehlt ohne Analyse. */
  ai?: AiBlend | null;
}

@Injectable({ providedIn: 'root' })
export class EquitiesApi {
  private readonly http = inject(HttpClient);

  list(query: string): Observable<EquityList> {
    return this.http.get<EquityList>('/api/equities', { params: query ? { q: query } : {} });
  }

  get(id: string): Observable<EquitySheet> {
    return this.http.get<EquitySheet>(`/api/equities/${encodeURIComponent(id)}`);
  }

  saveContact(contact: string): Observable<void> {
    return this.http.put<void>('/api/equities/contact', { contact });
  }

  removeContact(): Observable<void> {
    return this.http.delete<void>('/api/equities/contact');
  }
}
