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

/** Tiefe Kurse, die bis dahin mit 50, 25 und 10 % Chance mindestens einmal erreicht werden; `hit…`: so oft traf das früher zu. */
export interface OutlookDip { days: number; half: number; quarter: number; tenth: number; hitHalf: number; hitQuarter: number; hitTenth: number; checks: number }

/** Erwartetes Hoch oder Tief: Zeitraum und Kurse, je 80 % der Verläufe zwischen den äußeren Werten. */
export interface CycleStage { isTop: boolean; from: string; middle: string; to: string; p10: number; p25: number; p50: number; p75: number; p90: number }
/** Der gerade gesuchte Wendepunkt mit dem bisher äußersten Kurs; `holds`: Chance, dass er ein Jahr lang hält. */
export interface CycleTurn { isTop: boolean; day: string; price: number; holds: Record<ModelId, number>; ahead: CycleStage | null }
export interface CycleCheck { isTop: boolean; day: string; expected: number; actual: number; open: boolean }
export interface CycleView { current: CycleTurn; next: CycleStage[]; checks: CycleCheck[] }
/** Mittlerer Fehler der Spannen je Rechnung, je Zeitraum in `days`; kleiner ist besser. */
export interface OutlookComparison { from: string; days: number[]; mix: number[]; cycle: number[]; walk: number[] }
/** Ohne genügend frühere Zyklen gibt es nur die Rechnung `walk`. */
export interface Outlook { day: string; price: number; models: OutlookModel[]; cycle: CycleView | null; comparison: OutlookComparison | null; dips: OutlookDip[] }

export type WaveSetup = 'Third' | 'Fifth' | 'Correction';
export interface WavePoint { day: string; price: number; isTop: boolean; label: string }
export interface WaveCount { swing: number; setup: WaveSetup; up: boolean; points: WavePoint[]; target: number; limit: number; hits: number; cases: number; chance: number }

/** Trendlinie, die eine Stufe begrenzt. */
export interface DcaMark { id: 'two-year' | '200-week' | 'realized'; price: number }
/** Kursbereich mit der Rate darin; `upShare`: Anteil der früheren Tage, nach denen der Kurs ein Jahr später höher stand. */
export interface DcaStage { from: number | null; to: number | null; factor: number; days: number; phases: number; upShare: number }
/** Gestaffelte gegen gleich große Käufe: in welchem Anteil der Zeiträume billiger, und um wie viel im Mittel (negativ heißt billiger). */
export interface DcaRecord { years: number; windows: number; cheaper: number; median: number }
/** `stage`: Index der heutigen Stufe, teuerste zuerst. */
export interface DcaView { stage: number; marks: DcaMark[]; stages: DcaStage[]; usualUp: number; since: string; records: DcaRecord[] }

export interface ForecastView { start: string; closes: number[]; halvings: string[]; outlook: Outlook; waves: WaveCount[]; dca: DcaView | null }

@Injectable({ providedIn: 'root' })
export class ForecastApi {
  private readonly http = inject(HttpClient);

  /** `null`, solange zu wenige Kurse gespeichert sind. */
  view(): Observable<ForecastView | null> {
    return this.http.get<ForecastView | null>('/api/bitcoin/forecast');
  }
}
