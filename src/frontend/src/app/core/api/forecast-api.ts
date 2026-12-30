import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { AiProviderId } from './ai-api';
import type { WeekCandles } from './bitcoin-api';
import type { StockRange } from './equities-api';

/** Spannen je Tag ab heute (Index 0 = heute), in USD. */
export interface OutlookBands { p10: number[]; p25: number[]; p50: number[]; p75: number[]; p90: number[] }
/** Anteile von 0 bis 1; `inside80` und `inside50` stammen aus der Rückrechnung, `checks` ist 0, wenn es für den Zeitraum keine gibt. */
export interface OutlookHorizon { days: number; upShare: number; riseShare: number; fallShare: number; inside80: number; inside50: number; checks: number; /** So weit lag der Kurs früher in der Hälfte der Fälle höchstens neben der Mitte, als Anteil. */ typical?: number | null }
/** Wie genau die Prognose für diesen Coin früher war; `Best` nur bei Bitcoin. */
export type AccuracyGrade = 'Best' | 'Good' | 'Fair' | 'Rough';
/** `years`: Jahre, für die sich die Prognose prüfen ließ. */
export interface Accuracy { grade: AccuracyGrade; years: number }
/** `reached`: Anteil der Verläufe, die den Kurs bis zum jeweiligen Zeitraum mindestens einmal berühren. `isHigh`: bisheriges Allzeithoch. */
export interface OutlookLevel { price: number; factor: number; isHigh: boolean; reached: number[] }
export type DriverId = 'valuation' | 'trend' | 'money' | 'risk' | 'investors' | 'attention' | 'mood' | 'halving' | 'signals' | 'news' | 'bitcoin' | 'lead' | 'ai';
/** Einfluss auf die Prognose. `score`: Stand gegenüber der eigenen Vergangenheit von -2 (negativ) bis 2 (positiv); `push`: Verschiebung der Mitte je Zeitraum in `horizons`, als Anteil des Kurses. */
export interface OutlookDriver { id: DriverId; score: number | null; push: number[] }
/** Rechnung mit Zyklus, ohne Zyklus oder je zur Hälfte beides; `lead`: ein anderer Coin folgt der Bitcoin-Prognose. */
export type AppModelId = 'mix' | 'cycle' | 'walk' | 'lead';
/** `ai`: die Mischung mit eingerechneter Korrektur der KI. */
export type ModelId = AppModelId | 'ai';
export interface OutlookModel { id: ModelId; bands: OutlookBands; horizons: OutlookHorizon[]; levels: OutlookLevel[]; drivers: OutlookDriver[] }

/** Tiefe Kurse, die bis dahin mit 50, 25 und 10 % Chance mindestens einmal erreicht werden; `hit…`: so oft traf das früher zu. */
export interface OutlookDip { days: number; half: number; quarter: number; tenth: number; hitHalf: number; hitQuarter: number; hitTenth: number; checks: number }

/** Erwartetes Hoch oder Tief: Zeitraum und Kurse, je 80 % der Verläufe zwischen den äußeren Werten. */
export interface CycleStage { isTop: boolean; from: string; middle: string; to: string; p10: number; p25: number; p50: number; p75: number; p90: number }
/** Der gerade gesuchte Wendepunkt mit dem bisher äußersten Kurs; `holds`: Chance, dass er ein Jahr lang hält. */
export interface CycleTurn { isTop: boolean; day: string; price: number; holds: Record<'mix' | 'cycle' | 'walk', number>; ahead: CycleStage | null }
export interface CycleCheck { isTop: boolean; day: string; expected: number; actual: number; open: boolean }
export interface CycleView { current: CycleTurn; next: CycleStage[]; checks: CycleCheck[] }
/** Mittlerer Fehler der Spannen je Rechnung, je Zeitraum in `days`; kleiner ist besser. `mix`: die erste Rechnung, `cycle` ist bei anderen Coins leer. `plain`: nur aus der bisherigen Schwankung. */
export interface OutlookComparison { from: string; days: number[]; mix: number[]; cycle: number[]; walk: number[]; plain: number[] }
/** Ob die jüngste KI-Analyse noch zählt; sonst der Grund: zu alt, Termin vorbei, Kurs weggelaufen oder bisher schlechter als die App. */
export type AiFreshness = 'Active' | 'Old' | 'Event' | 'Moved' | 'Worse';
/** `weight`: Anteil, mit dem die Korrektur eingeht. `event`: Termin, der sie überholt. `model` fehlt, wenn sie nicht mehr zählt. */
export interface AiBlend { analysisId: string; provider: AiProviderId; createdAtUtc: string; state: AiFreshness; weight: number; endsAtUtc: string; event: string | null; model: OutlookModel | null; /** Nur bei einzelnen Aktien, siehe `EquitySheet.ai`. */ stock?: StockRange[] | null }
/** Ohne genügend frühere Zyklen gibt es nur die Rechnung `walk`. `beta`: um wie viel sich ein anderer Coin bewegt, wenn Bitcoin sich um 1 bewegt. */
export interface Outlook { day: string; price: number; models: OutlookModel[]; cycle: CycleView | null; comparison: OutlookComparison | null; dips: OutlookDip[]; scenarios: ScenarioView[]; beta?: number | null; accuracy?: Accuracy | null }

export interface WavePoint { day: string; price: number; isTop: boolean; label: string }
/** Pfeil eines Szenarios zum Bereich zwischen `from` (zuerst erreicht) und `to`. `chance`: Anteil aller Verläufe, die bis hierhin so laufen; `early` bis `late`: wann die mittlere Hälfte davon ankam. */
export interface ScenarioStep { label: string; up: boolean; from: number; to: number; chance: number; early: string; middle: string; late: string }
/** `Count`: die Zählung läuft weiter, `Turn`: erst Gegenbewegung, dann Wende, `Straight`: ohne Gegenbewegung weiter, `Broken`: die Zählung war falsch. */
export type ScenarioKind = 'Count' | 'Turn' | 'Straight' | 'Broken';
/** Hinter `limit` ist das Szenario hinfällig. */
export interface Scenario { kind: ScenarioKind; chance: number; limit: number; steps: ScenarioStep[]; route?: WaveRoute | null }
/** `level`: früherer Wendekurs, an dem der Verlauf dreht; `goal`: Ziel eines Schritts statt eines Schwungs dazwischen. */
export interface RoutePoint { day: string; price: number; level: number | null; goal: boolean }
/** Beispielhafter Verlauf. `low` und `high`: Korridor von 80 % der Verläufe mit diesem Szenario, ab heute alle `every` Tage. */
export interface WaveRoute { points: RoutePoint[]; every: number; low: number[]; high: number[] }
/** Unterstützung oder Widerstand: Kurs, an dem es früher mehrfach drehte. */
export interface PriceLevel { price: number; turns: number }
/** Rückrechnung des wahrscheinlichsten Szenarios: im Schnitt genannte Chance und wie oft es eintrat. */
export interface ScenarioRecord { cases: number; named: number; happened: number; /** Anteil der Tage im Korridor, wenn es eintrat. */ inside?: number | null }
export type ScaleId = 'weeks' | 'months' | 'years';
/** Elliott-Zählung bis heute und die Szenarien danach, das wahrscheinlichste zuerst; `open`: Anteil ohne eines davon. */
export interface ScenarioView { id: ScaleId; days: number; swing: number; running: string; up: boolean; points: WavePoint[]; scenarios: Scenario[]; open: number; record: ScenarioRecord | null; levels?: PriceLevel[] }

/** Kursbereich, der gemessen am Vergleichswert selten so günstig war. `gain` und `drop`: mittlere Veränderung nach einem Jahr und tiefster Stand dazwischen. `reached`: Chance binnen 90 und 365 Tagen. */
export interface BuyZone { from: number | null; to: number; rarity: number; days: number; phases: number; upShare: number; gain: number; drop: number; reached: number[] }
export interface BuyCheck { days: number; phases: number; upShare: number; gain: number }
/** Nur in den Zonen kaufen gegen wöchentlich gleich viel: Anteil der Zeiträume mit mehr Vermögen und mittlerer Unterschied. */
export interface BuyWaiting { years: number; windows: number; better: number; median: number }
/** Günstige Zonen, höchste zuerst; `zone` ist −1, wenn der Kurs über allen liegt. `trust`: wie gut frühere Fälle die Zonen belegen. */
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

/** Bitcoins großer Trend: Anstieg, Korrektur ab 15 % unter dem Hoch, Bärenmarkt ab 45 %. */
export type TrendPhase = 'Rise' | 'Correction' | 'Bear';
/** Korrektur von Bitcoin im Bullenmarkt, bis er sein Hoch wieder überbot. `bitcoin`, `coin`: tiefster Stand, `coinAfter`: Stand des Coins am Ende, alles gegenüber dem Beginn. `open`: läuft noch. */
export interface GrindSpell { from: string; to: string; open: boolean; bitcoin: number; coin: number; coinAfter: number }
/** Nächste solche Phase nach den Verläufen: Chance auf einen Beginn binnen `within` Tagen; tiefster Stand des Coins und Dauer in Tagen, je Viertel, Mitte, Dreiviertel. */
export interface GrindAhead { chance: number; within: number; coin: number[]; days: number[] }
/** `phase` seit `since`, `fromHigh`: Abstand von Bitcoin zum Hoch. */
export interface GrindView { phase: TrendPhase; since: string; fromHigh: number; past: GrindSpell[]; next: GrindAhead | null }

export interface ForecastCoin { symbol: string; name: string }
/** `since`: seit diesem Tag sind Kurse bekannt; `closes` beginnt erst bei `start`. */
export interface ForecastView { /** Das Backend rechnet gerade mit neuen Kursen; dies ist der letzte Stand. */ refreshing?: boolean; coin: ForecastCoin; start: string; closes: number[]; halvings: string[]; since: string; outlook: Outlook; buy: BuyView | null; boxes: PriceBox[]; /** Nur bei Bitcoin und nur, wenn es eine Analyse gibt. */ ai?: AiBlend | null; /** Nur bei Bitcoin. */ signals?: ClearSignals | null; /** Zermürbende Phasen; nicht bei Bitcoin. */ grind?: GrindView | null }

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

  /** Wochenkerzen, Bitcoin seit 2010, andere Coins seit 2017; `null`, solange keine Kurse gespeichert sind. */
  candles(symbol: string): Observable<WeekCandles | null> {
    return this.http.get<WeekCandles | null>(`/api/forecast/${symbol}/candles`);
  }
}
