import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { ClassId } from '../navigation/areas';
import { MonthReturn } from './market-api';

/** Half ein Signal früher in beiden Zeiträumen, nur in einem, in keinem, oder ist zu wenig bekannt? */
export type SignalVerdict = 'Helped' | 'Mixed' | 'Useless' | 'Thin';

/** Ein Zeitraum: Bei `better` von `markets` Werten lief das Jahr nach dem Signal besser als ein beliebiges; `gain` ist der mittlere Unterschied (logarithmisch, mal 100), `cases` die Zahl der Folgejahre, die sich nicht überschneiden. */
export interface SignalHalf { from: number; to: number; markets: number; better: number; gain: number; cases: number }

/** Zeugnis eines Signals. `up`: üblich ein gutes Zeichen; `level`: seine Schwelle. */
export interface SignalRecord { id: string; indicator: string; up: boolean; level: number | null; verdict: SignalVerdict; halves: SignalHalf[] }

/** `active`: Signale, die beim letzten Kurs bestehen. */
export interface BoardAsset { id: string; name: string; group: string; monthly: boolean; day: string; active: string[] }
export interface IndicatorBoard { class: string; currency: string; assets: BoardAsset[]; records: SignalRecord[]; monthRecords: SignalRecord[]; missing: string[] }

export type IndicatorId = 'ma50' | 'ma200' | 'week200' | 'month10' | 'mayer' | 'rsi' | 'weekRsi' | 'macd' | 'macdSignal' | 'bandUpper' | 'bandLower' | 'bandPosition' | 'drawdown' | 'momentum' | 'volatility' | 'relative';

/** Alle Indikatoren eines Werts. `days` zählt ab `start`; `unit` ist `null`, wenn der Kurs nur ein Index ist (heute 100) und leer bei Coins; `compared`: Maßstab der relativen Stärke. */
export interface IndicatorView {
  id: string; name: string; note: string; monthly: boolean; currency: string; unit: string | null; start: string; days: number[]; closes: number[];
  lines: Partial<Record<IndicatorId, (number | null)[]>>; active: string[]; months: MonthReturn[]; compared: string | null;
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
}
