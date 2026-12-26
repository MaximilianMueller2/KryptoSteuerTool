import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type TimeframeId = '1h' | '4h' | '1d' | '1w';
export type TrendState = 'Up' | 'Down' | 'Mixed';
/** `Forming`: noch kein Ausbruch, `Active`: Ziel und Stopp noch nicht erreicht. */
export type PatternState = 'Forming' | 'Active' | 'Target' | 'Stopped' | 'Expired';
/** Merkmale, an denen Böden und Hochs festgemacht werden. */
export type TurnSign = 'Stretched' | 'Momentum' | 'Volume' | 'Rejection' | 'Stalled' | 'Level';
export type PatternId =
  | 'DoubleTop' | 'DoubleBottom' | 'TripleTop' | 'TripleBottom' | 'HeadAndShoulders' | 'InverseHeadAndShoulders' | 'RoundingTop' | 'RoundingBottom' | 'BearishDiamond' | 'BullishDiamond'
  | 'AscendingTriangle' | 'DescendingTriangle' | 'SymmetricTriangle' | 'ExpandingTriangle' | 'RisingWedge' | 'FallingWedge' | 'Rectangle' | 'BullishFlag' | 'BearishFlag' | 'BullishPennant' | 'BearishPennant'
  | 'CupAndHandle' | 'InverseCupAndHandle' | 'BullishBat' | 'BearishBat' | 'BullishAbcd' | 'BearishAbcd' | 'BullishThreeDrives' | 'BearishThreeDrives'
  | 'Hammer' | 'HangingMan' | 'InvertedHammer' | 'ShootingStar' | 'BullishEngulfing' | 'BearishEngulfing' | 'MorningStar' | 'EveningStar' | 'ThreeWhiteSoldiers' | 'ThreeBlackCrows' | 'Doji' | 'SpinningTop'
  | 'SupportTest' | 'ResistanceTest' | 'GoldenCross' | 'DeathCross' | 'BottomZone' | 'TopZone';

export interface ChartCoin { symbol: string; name: string }
/** Spaltenweise; `time` ist der Beginn der Kerze in Sekunden seit 1970, die letzte Kerze läuft noch. */
export interface CandleColumns { time: number[]; open: number[]; high: number[]; low: number[]; close: number[]; volume: number[] }
export interface SwingPoint { index: number; price: number; isTop: boolean; label: 'HH' | 'HL' | 'LH' | 'LL' | null }
export interface Trend { state: TrendState; since: number; breakAt: number | null; broken: boolean }
export interface PriceLevel { price: number; touches: number; isSupport: boolean }
export interface ChartPoint { index: number; price: number; label: string | null }
/** `up` ist `null`, solange ein Muster in beide Richtungen ausbrechen kann. Stellen sind Kerzen. */
export interface ChartPattern {
  id: PatternId; up: boolean | null; start: number; known: number; entry: number | null; trigger: number; stop: number | null; target: number | null; state: PatternState; exit: number | null; outline: ChartPoint[][];
}
export interface ChartSignal { id: PatternId; up: boolean | null; first: number; at: number }
export interface TurnZone { isTop: boolean; from: number; signal: number; to: number; low: number; high: number; score: number; confirmed: number | null; broken: number | null }
export interface ChartView {
  symbol: string; timeframe: TimeframeId; loadedAt: string; candles: CandleColumns; price: number; trend: Trend; swings: SwingPoint[]; levels: PriceLevel[]; patterns: ChartPattern[]; signals: ChartSignal[];
  zones: TurnZone[]; bottom: TurnSign[]; top: TurnSign[];
}
export interface ChartSummary {
  timeframe: TimeframeId; price: number; trend: Trend; bottom: TurnSign[]; top: TurnSign[]; bottomZone: TurnZone | null; topZone: TurnZone | null; patterns: ChartPattern[]; signals: ChartSignal[];
  support: number | null; resistance: number | null;
}

export type Verdict = 'few' | 'chance' | 'hint' | 'better' | 'worse';
/** `usual`: Anteil bei beliebigen Einstiegen; `average` und `retest`: Ergebnis nach Gebühren je eingesetztem Risiko. */
export interface StudyRow { timeframe: TimeframeId; id: PatternId; up: boolean; cases: number; right: number; usual: number; average: number; retest: number | null; retestCases: number; verdict: Verdict }
export interface StudyZone { timeframe: TimeframeId; isTop: boolean; zones: number; held: number; usualHeld: number; turns: number; caught: number }
export interface ChartStudy { until: string; coins: string[]; rows: StudyRow[]; zones: StudyZone[] }

@Injectable({ providedIn: 'root' })
export class ChartApi {
  private readonly http = inject(HttpClient);

  coins(): Observable<ChartCoin[]> {
    return this.http.get<ChartCoin[]>('/api/charts/coins');
  }

  study(): Observable<ChartStudy> {
    return this.http.get<ChartStudy>('/api/charts/study');
  }

  /** Was auf allen Zeitebenen gerade gilt. */
  summary(symbol: string): Observable<ChartSummary[]> {
    return this.http.get<ChartSummary[]>(`/api/charts/${symbol}`);
  }

  view(symbol: string, timeframe: TimeframeId): Observable<ChartView> {
    return this.http.get<ChartView>(`/api/charts/${symbol}/${timeframe}`);
  }
}
