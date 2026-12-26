import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Spannen je Tag ab heute (Index 0 = heute), in USD. */
export interface OutlookBands { p10: number[]; p25: number[]; p50: number[]; p75: number[]; p90: number[] }
/** Anteile von 0 bis 1; `inside80` und `inside50` stammen aus der Rückrechnung, `checks` ist 0, wenn es für den Zeitraum keine gibt. */
export interface OutlookHorizon { days: number; upShare: number; riseShare: number; fallShare: number; inside80: number; inside50: number; checks: number }
/** `reached`: Anteil der Verläufe, die den Kurs bis zum jeweiligen Zeitraum mindestens einmal berühren. `isHigh`: bisheriges Allzeithoch. */
export interface OutlookLevel { price: number; factor: number; isHigh: boolean; reached: number[] }
/** Rechnung mit Zyklus, ohne Zyklus oder je zur Hälfte beides. */
export type ModelId = 'mix' | 'cycle' | 'walk';
export interface OutlookModel { id: ModelId; bands: OutlookBands; horizons: OutlookHorizon[]; levels: OutlookLevel[] }

/** Erwartetes Hoch oder Tief: Zeitraum und Kurse, je 80 % der Verläufe zwischen den äußeren Werten. */
export interface CycleStage { isTop: boolean; from: string; middle: string; to: string; p10: number; p25: number; p50: number; p75: number; p90: number }
/** Der gerade gesuchte Wendepunkt mit dem bisher äußersten Kurs; `holds`: Chance, dass er ein Jahr lang hält. */
export interface CycleTurn { isTop: boolean; day: string; price: number; holds: Record<ModelId, number>; ahead: CycleStage | null }
export interface CycleCheck { isTop: boolean; day: string; expected: number; actual: number; open: boolean }
export interface CycleView { current: CycleTurn; next: CycleStage[]; checks: CycleCheck[] }
/** Mittlerer Fehler der Spannen je Rechnung, je Zeitraum in `days`; kleiner ist besser. */
export interface OutlookComparison { from: string; days: number[]; mix: number[]; cycle: number[]; walk: number[] }
/** Ohne genügend frühere Zyklen gibt es nur die Rechnung `walk`. */
export interface Outlook { day: string; price: number; models: OutlookModel[]; cycle: CycleView | null; comparison: OutlookComparison | null }

export type WaveSetup = 'Third' | 'Fifth' | 'Correction';
export interface WavePoint { day: string; price: number; isTop: boolean; label: string }
export interface WaveCount { swing: number; setup: WaveSetup; up: boolean; points: WavePoint[]; target: number; limit: number; hits: number; cases: number; chance: number }

export type PatternKind = 'DoubleTop' | 'DoubleBottom' | 'HeadAndShoulders' | 'InverseHeadAndShoulders' | 'AscendingTriangle' | 'DescendingTriangle' | 'SymmetricTriangle' | 'GoldenCross' | 'DeathCross';
export interface PatternStats { kind: PatternKind; up: boolean; cases: number; right: number; usual: number; last: { day: string; price: number; change: number | null } }

export interface ForecastView { start: string; closes: number[]; halvings: string[]; outlook: Outlook; waves: WaveCount[]; patterns: PatternStats[] }

@Injectable({ providedIn: 'root' })
export class ForecastApi {
  private readonly http = inject(HttpClient);

  /** `null`, solange zu wenige Kurse gespeichert sind. */
  view(): Observable<ForecastView | null> {
    return this.http.get<ForecastView | null>('/api/bitcoin/forecast');
  }
}
