import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { ClassId } from '../navigation/areas';
import { MonthReturn } from './market-api';

/** Half ein Signal früher in beiden Zeiträumen, nur in einem, in keinem, oder ist zu wenig bekannt? */
export type SignalVerdict = 'Helped' | 'Mixed' | 'Useless' | 'Thin';

/** Ein Zeitraum: Bei `better` von `markets` Werten lief das Jahr nach dem Signal besser als ein beliebiges; `gain` ist der mittlere Unterschied (logarithmisch, mal 100), `cases` die Zahl der Folgejahre, die sich nicht überschneiden. */
export interface SignalHalf { from: number; to: number; markets: number; better: number; gain: number; cases: number }

/** Was bei einem einzelnen Wert auf ein Signal folgte, gemessen wie `SignalHalf.gain`; `null`, wenn es dort zu selten vorkam. */
export interface OwnRecord { id: string; first: number | null; second: number | null }

/** Zeugnis eines Signals. `up`: üblich ein gutes Zeichen; `level`: seine Schwelle; `own`: dasselbe nur für den gezeigten Wert. */
export interface SignalRecord { id: string; indicator: string; up: boolean; level: number | null; verdict: SignalVerdict; halves: SignalHalf[]; own?: OwnRecord & { name: string } }

/** `active`: Signale, die beim letzten Kurs bestehen. */
export interface BoardAsset { id: string; name: string; note: string; group: string; monthly: boolean; day: string; active: string[] }
export interface IndicatorBoard { class: string; currency: string; assets: BoardAsset[]; records: SignalRecord[]; monthRecords: SignalRecord[]; missing: string[] }

export type IndicatorId = 'ma50' | 'ma200' | 'week200' | 'month10' | 'mayer' | 'rsi' | 'weekRsi' | 'macd' | 'macdSignal' | 'bandUpper' | 'bandLower' | 'bandPosition' | 'drawdown' | 'momentum' | 'volatility' | 'relative';

/** Alle Indikatoren eines Werts. `days` zählt ab `start`; `unit` ist `null`, wenn der Kurs nur ein Index ist (heute 100) und leer bei Coins; `compared`: Maßstab der relativen Stärke. */
export interface IndicatorView {
  id: string; name: string; note: string; monthly: boolean; currency: string; unit: string | null; start: string; days: number[]; closes: number[];
  lines: Partial<Record<IndicatorId, (number | null)[]>>; active: string[]; months: MonthReturn[]; compared: string | null;
}

export type FactorId = 'buffett' | 'cape' | 'premium' | 'dividend' | 'vix' | 'spread' | 'mood' | 'curve' | 'yield10' | 'shortRate' | 'inflation' | 'sahm' | 'realPrice' | 'goldSilver' | 'cot' | 'optionVolatility' | 'realYield' | 'dollar' | 'copperGold';

/** Verlauf eines Fach-Indikators mit eigenem Beginn. `rank`: Anteil der früheren Werte darunter, 0 bis 100. */
export interface FactorLine { id: FactorId; start: string; days: number[]; values: number[]; rank: number | null }

export type Zone = 'low' | 'middle' | 'high';
/** `yearly`: mittlere Veränderung je Jahr in Prozent; `null`, wenn die Lage nicht vorkam. */
export interface LaterGroup { key: Zone; months: number; yearly: number | null }
/** Beginn der Folgezeiträume von `from` bis `to`; `cases` davon überschneiden sich nicht. */
export interface LaterHalf { from: number; to: number; cases: number; groups: LaterGroup[] }
/** Was in den `years` Jahren nach günstigen (low), mittleren und teuren (high) Zeiten kam; `now`: heutige Lage. */
export interface LaterReturns { indicator: FactorId; years: number; now: Zone | null; halves: LaterHalf[] }

/** Mittlere Veränderung je Monat in Prozent vor und ab `split`. `steady`: Monate, die beide Male auf derselben Seite des Durchschnitts lagen. */
export interface SeasonView { from: number; split: number; to: number; months: { month: number; first: number; second: number }[]; steady: number }
export interface WinterRecord { verdict: SignalVerdict; halves: SignalHalf[] }

/** Bewertung, Stimmung, Umfeld und Saison eines Aktienmarkts oder Rohstoffs. `missing`: Indikatoren, zu denen noch Daten fehlen. */
export interface FactorView {
  id: string; name: string; lines: FactorLine[]; records: SignalRecord[]; own: OwnRecord[]; active: string[]; later: LaterReturns[]; season: SeasonView | null; winter: WinterRecord | null; missing: FactorId[];
}

@Injectable({ providedIn: 'root' })
export class IndicatorApi {
  private readonly http = inject(HttpClient);

  board(kind: ClassId): Observable<IndicatorBoard> {
    return this.http.get<IndicatorBoard>(`/api/market/indicators/${kind}`);
  }

  view(kind: ClassId, id: string): Observable<IndicatorView> {
    return this.http.get<IndicatorView>(`/api/market/indicators/${kind}/${encodeURIComponent(id)}`);
  }

  factors(kind: ClassId, id: string): Observable<FactorView> {
    return this.http.get<FactorView>(`/api/market/factors/${kind}/${encodeURIComponent(id)}`);
  }
}
