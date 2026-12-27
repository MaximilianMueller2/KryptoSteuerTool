import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { AiProviderId } from './ai-api';

/** Spannen je Tag ab heute (Index 0 = heute), in USD. */
export interface OutlookBands { p10: number[]; p25: number[]; p50: number[]; p75: number[]; p90: number[] }
/** Anteile von 0 bis 1; `inside80` und `inside50` stammen aus der Rückrechnung, `checks` ist 0, wenn es für den Zeitraum keine gibt. */
export interface OutlookHorizon { days: number; upShare: number; riseShare: number; fallShare: number; inside80: number; inside50: number; checks: number }
/** `reached`: Anteil der Verläufe, die den Kurs bis zum jeweiligen Zeitraum mindestens einmal berühren. `isHigh`: bisheriges Allzeithoch. */
export interface OutlookLevel { price: number; factor: number; isHigh: boolean; reached: number[] }
export type DriverId = 'valuation' | 'trend' | 'money' | 'risk' | 'investors' | 'attention' | 'mood' | 'halving' | 'signals' | 'bitcoin' | 'ai';
/** Einfluss auf die Prognose. `score`: Stand gegenüber der eigenen Vergangenheit von -2 (bearish) bis 2 (bullish); `push`: Verschiebung der Mitte je Zeitraum in `horizons`, als Anteil des Kurses. */
export interface OutlookDriver { id: DriverId; score: number | null; push: number[] }
/** Rechnung mit Zyklus, ohne Zyklus oder je zur Hälfte beides. */
export type AppModelId = 'mix' | 'cycle' | 'walk';
/** `ai`: die Mischung mit eingerechneter Korrektur der KI. */
export type ModelId = AppModelId | 'ai';
export interface OutlookModel { id: ModelId; bands: OutlookBands; horizons: OutlookHorizon[]; levels: OutlookLevel[]; drivers: OutlookDriver[] }

/** Tiefe Kurse, die bis dahin mit 50, 25 und 10 % Chance mindestens einmal erreicht werden; `hit…`: so oft traf das früher zu. */
export interface OutlookDip { days: number; half: number; quarter: number; tenth: number; hitHalf: number; hitQuarter: number; hitTenth: number; checks: number }

/** Erwartetes Hoch oder Tief: Zeitraum und Kurse, je 80 % der Verläufe zwischen den äußeren Werten. */
export interface CycleStage { isTop: boolean; from: string; middle: string; to: string; p10: number; p25: number; p50: number; p75: number; p90: number }
/** Der gerade gesuchte Wendepunkt mit dem bisher äußersten Kurs; `holds`: Chance, dass er ein Jahr lang hält. */
export interface CycleTurn { isTop: boolean; day: string; price: number; holds: Record<AppModelId, number>; ahead: CycleStage | null }
export interface CycleCheck { isTop: boolean; day: string; expected: number; actual: number; open: boolean }
export interface CycleView { current: CycleTurn; next: CycleStage[]; checks: CycleCheck[] }
/** Mittlerer Fehler der Spannen je Rechnung, je Zeitraum in `days`; kleiner ist besser. `plain`: nur aus der bisherigen Schwankung. */
export interface OutlookComparison { from: string; days: number[]; mix: number[]; cycle: number[]; walk: number[]; plain: number[] }
/** Ob die jüngste KI-Analyse noch zählt; sonst der Grund: zu alt, Termin vorbei, Kurs weggelaufen oder bisher schlechter als die App. */
export type AiFreshness = 'Active' | 'Old' | 'Event' | 'Moved' | 'Worse';
/** `weight`: Anteil, mit dem die Korrektur eingeht. `event`: Termin, der sie überholt. `model` fehlt, wenn sie nicht mehr zählt. */
export interface AiBlend { analysisId: string; provider: AiProviderId; createdAtUtc: string; state: AiFreshness; weight: number; endsAtUtc: string; event: string | null; model: OutlookModel | null }
/** Ohne genügend frühere Zyklen gibt es nur die Rechnung `walk`. */
export interface Outlook { day: string; price: number; models: OutlookModel[]; cycle: CycleView | null; comparison: OutlookComparison | null; dips: OutlookDip[] }

export type WaveSetup = 'Third' | 'Fifth' | 'Correction';
export interface WavePoint { day: string; price: number; isTop: boolean; label: string }
export interface WaveCount { swing: number; setup: WaveSetup; up: boolean; points: WavePoint[]; target: number; limit: number; hits: number; cases: number; chance: number }

/** Kursbereich, der gemessen am Vergleichswert selten so günstig war. `gain` und `drop`: mittlere Veränderung nach einem Jahr und tiefster Stand dazwischen. `reached`: Chance binnen 90 und 365 Tagen. */
export interface BuyZone { from: number | null; to: number; rarity: number; days: number; phases: number; upShare: number; gain: number; drop: number; reached: number[] }
export interface BuyCheck { days: number; phases: number; upShare: number; gain: number }
/** Nur in den Zonen kaufen gegen wöchentlich gleich viel: Anteil der Zeiträume mit mehr Vermögen und mittlerer Unterschied. */
export interface BuyWaiting { years: number; windows: number; better: number; median: number }
/** Kaufzonen, höchste zuerst; `zone` ist −1, wenn der Kurs über allen liegt. `trust`: wie gut frühere Fälle die Zonen belegen. */
export interface BuyView {
  mark: 'realized' | '200-week'; markPrice: number; trust: 'Good' | 'Thin' | 'None'; zone: number; zones: BuyZone[]; past: BuyCheck; check: BuyCheck | null; usualUp: number; usualGain: number; waiting: BuyWaiting[]; since: string;
}

/** Bereich um ein Tief (Kauf) oder Hoch (Verkauf) des Zyklus. `start` bis `end`: wann der Zyklus es erwarten lässt; `chance`: bis dahin erreicht, `touched`: erster Tag; `year`: Chance binnen eines Jahres, falls der Zyklus später dreht. */
export interface PriceBox { isSell: boolean; from: number; to: number; chance: number; start: string; end: string; touched: string | null; year: number | null }

export type SignalId = '200-week' | 'realized-price' | 'puell-low' | 'lth-sopr' | 'seller-exhaustion' | 'trend-break' | 'puell-high' | 'rhodl' | 'rotation';
/** Ein Jahr nach dem Signal, je Zeitabschnitt ab `from`: Anteil höherer Kurse, mittlere Veränderung und der übliche Anteil. */
export interface SignalEra { from: number; phases: number; upShare: number; change: number; usualUp: number }
/** `active` ist `null`, wenn heute Daten fehlen; `since`: Beginn der laufenden Phase, `last`: letzter Tag, falls es nicht anliegt. `holds`: wirkte in allen Zeitabschnitten gleich. */
export interface ClearSignal { id: SignalId; kind: 'Bottom' | 'Top' | 'Watch'; active: boolean | null; since: string | null; last: string | null; eras: SignalEra[]; holds: boolean }
export interface ClearSignals { signals: ClearSignal[] }

export interface ForecastCoin { symbol: string; name: string }
/** `since`: seit diesem Tag sind Kurse bekannt; `closes` beginnt erst bei `start`. */
export interface ForecastView { coin: ForecastCoin; start: string; closes: number[]; halvings: string[]; since: string; outlook: Outlook; waves: WaveCount[]; buy: BuyView | null; boxes: PriceBox[]; /** Nur bei Bitcoin und nur, wenn es eine Analyse gibt. */ ai?: AiBlend | null; /** Nur bei Bitcoin. */ signals?: ClearSignals | null; }

@Injectable({ providedIn: 'root' })
export class ForecastApi {
  private readonly http = inject(HttpClient);

  coins(): Observable<ForecastCoin[]> {
    return this.http.get<ForecastCoin[]>('/api/forecast/coins');
  }

  /** `null`, solange zu wenige Kurse gespeichert sind. */
  view(symbol: string): Observable<ForecastView | null> {
    return this.http.get<ForecastView | null>(`/api/forecast/${symbol}`);
  }
}
