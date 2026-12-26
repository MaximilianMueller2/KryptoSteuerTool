import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Spannen je Tag ab heute (Index 0 = heute), in USD. */
export interface OutlookBands { p10: number[]; p25: number[]; p50: number[]; p75: number[]; p90: number[] }
/** Anteile von 0 bis 1; `inside80` und `inside50` stammen aus der Rückrechnung. */
export interface OutlookHorizon { days: number; upShare: number; inside80: number; inside50: number; checks: number }
/** `reached`: Anteil der Verläufe, die den Kurs bis zum jeweiligen Zeitraum mindestens einmal berühren. */
export interface OutlookLevel { price: number; factor: number; reached: number[] }
export interface Outlook { day: string; price: number; bands: OutlookBands; horizons: OutlookHorizon[]; levels: OutlookLevel[] }

export type WaveSetup = 'Third' | 'Fifth' | 'Correction';
export interface WavePoint { day: string; price: number; isTop: boolean; label: string }
export interface WaveCount { swing: number; setup: WaveSetup; up: boolean; points: WavePoint[]; target: number; limit: number; hits: number; cases: number; chance: number }

export type PatternKind = 'DoubleTop' | 'DoubleBottom' | 'HeadAndShoulders' | 'InverseHeadAndShoulders' | 'AscendingTriangle' | 'DescendingTriangle' | 'SymmetricTriangle' | 'GoldenCross' | 'DeathCross';
export interface PatternStats { kind: PatternKind; up: boolean; cases: number; right: number; usual: number; last: { day: string; price: number; change: number | null } }

export interface ForecastView { start: string; closes: number[]; outlook: Outlook; waves: WaveCount[]; patterns: PatternStats[] }

@Injectable({ providedIn: 'root' })
export class ForecastApi {
  private readonly http = inject(HttpClient);

  /** `null`, solange zu wenige Kurse gespeichert sind. */
  view(): Observable<ForecastView | null> {
    return this.http.get<ForecastView | null>('/api/bitcoin/forecast');
  }
}
