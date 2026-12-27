import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface DayValue { day: string; value: number }
export interface DateRange { from: string; to: string }
export interface DayRange { min: number; max: number }
export interface CycleExtreme { day: string; price: number; isTop: boolean; confirmed: boolean }

export type LineName = 'day50' | 'day200' | 'week200' | 'week20' | 'week21' | 'year2' | 'year2x5' | 'pi111' | 'pi350x2' | 'strength' | 'balanced' | 'terminal';

export interface BitcoinPrice { usd: number; eur: number | null; change24h: number | null; atUtc: string }

export interface BitcoinView {
  /** Das Backend lädt gerade neue Daten; dies ist der letzte Stand. */
  refreshing?: boolean;
  /** Tag des ersten Kurses; danach folgt jeder Kalendertag. */
  start: string | null;
  closes: number[];
  filledDays: number;
  price: BitcoinPrice | null;
  lines: Record<LineName, (number | null)[]>;
  /** log10(Kurs) = intercept + slope · log10(Tage seit 09.01.2009); edges sind die Bandgrenzen dazu. */
  rainbow: { slope: number; intercept: number; edges: number[] } | null;
  rainbowPosition: number | null;
  extremes: CycleExtreme[];
  halvings: string[];
  theory: { halvingToTop: DayRange | null; topToLow: DayRange | null; nextHalving: string; nextLow: DateRange | null; nextTop: DateRange | null };
  piCrosses: string[];
  fearGreed: DayValue[];
  fedRate: DayValue[];
  /** Bilanzsumme der US-Notenbank in Mio. $, ein Wert je Woche. */
  fedBalance: DayValue[];
  gauge: { value: number; rainbow: number | null; twoYear: number | null; fearGreed: number | null } | null;
  sources: { id: string; provider: string; website: string; checkedAtUtc: string | null; error: string | null }[];
}

export interface LiquidationLevel { from: number; to: number; longUsd: number; shortUsd: number }
export type MarketPhase = 'Bear' | 'Correction' | 'Bull';
/** Größter geschätzter Bereich einer Seite; `chance` und `usual` (irgendein Kurs in gleichem Abstand) für 7, 14 und 30 Tage. */
export interface LiquidationTarget { shorts: boolean; from: number; to: number; usd: number; chance: number[]; usual: number[] }
export interface LiquidationView {
  phase: MarketPhase | null;
  targets: LiquidationTarget[];
  price: number;
  fromUtc: string;
  toUtc: string;
  levels: LiquidationLevel[];
  leverages: { factor: number; share: number }[];
}

/** Wochenkerzen in USD ab `start`, einem Montag; die letzte läuft noch. `days`: Schlusskurs je Tag ab demselben Tag. */
export interface WeekCandles { start: string; open: number[]; high: number[]; low: number[]; close: number[]; days: number[]; provider: string; website: string }

@Injectable({ providedIn: 'root' })
export class BitcoinApi {
  private readonly http = inject(HttpClient);

  /** Gespeicherter Stand, ohne Internet. */
  view(): Observable<BitcoinView> {
    return this.http.get<BitcoinView>('/api/bitcoin');
  }

  /** Wochenkerzen seit 2010; `null`, solange keine Kurse gespeichert sind. */
  candles(): Observable<WeekCandles | null> {
    return this.http.get<WeekCandles | null>('/api/bitcoin/candles');
  }

  /** Lädt fällige Marktdaten nach und liefert den neuen Stand. */
  refresh(): Observable<BitcoinView> {
    return this.http.post<BitcoinView>('/api/bitcoin/refresh', {});
  }

  /** Nur der aktuelle Kurs, für die laufende Anzeige. */
  price(): Observable<BitcoinPrice | null> {
    return this.http.get<BitcoinPrice | null>('/api/bitcoin/price');
  }

  /** `null`, wenn die Börse zu wenig Daten liefert. */
  liquidations(): Observable<LiquidationView | null> {
    return this.http.get<LiquidationView | null>('/api/bitcoin/liquidations');
  }
}
