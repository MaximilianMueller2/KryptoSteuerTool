import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { ClassId } from '../navigation/areas';
import { AiBlend, BuyView } from './forecast-api';

/** Veränderungen gegenüber heute, 0,1 = 10 % höher; 10, 25, 50, 75 und 90 % der früheren Ausgänge lagen darunter. `up`, `rise`, `fall`: Chance auf mehr als heute, mindestens 10 % mehr und mindestens 10 % weniger. */
export interface OutlookRange { low: number; lowMid: number; mid: number; highMid: number; high: number; up: number; rise: number; fall: number }
/** Rückrechnung: `inside` und `insideAll`: Anteil im weiten Bereich für diesen Wert und für alle der Gruppe; `periods`: getrennte Zeiträume; `miss`: übliche Abweichung der Mitte, `plainMiss` die einer einfachen Fortschreibung. */
export interface HorizonRecord { inside: number; insideAll: number; periods: number; from: number; miss: number; plainMiss: number; width: number }
/** `Shown`: traf früher verlässlich; `Unsure`: Spanne traf zu selten oder war zu weit; `Thin`: zu wenig Geschichte. */
export type HorizonState = 'Shown' | 'Unsure' | 'Thin';
export interface AssetHorizon { months: number; state: HorizonState; range: OutlookRange | null; record: HorizonRecord | null }
export interface AssetDip { months: number; half: number; quarter: number; tenth: number; hitHalf: number; hitQuarter: number; hitTenth: number }
/** `growth`: angenommener Anstieg im Jahr; `swing`, `usualSwing`: Schwankung zuletzt und üblich; `pull`: Wirkung des Abstands zum 200-Week MA auf ein Jahr; `stocks`: Stand der Lager gegen das Übliche der Jahreszeit in Prozent und seine Wirkung auf sechs Monate, nur wo er zählt. */
export interface AssetForecast { day: string; growth: number; swing: number | null; usualSwing: number | null; pull: { distance: number; shift: number } | null; stocks?: { known: string; percent: number; shift: number } | null; horizons: AssetHorizon[]; dips: AssetDip[] }

export interface OutlookAsset { id: string; name: string; note: string; group: string; monthly: boolean; day: string; year: OutlookRange | null }
export interface OutlookBoard { class: string; currency: string; assets: OutlookAsset[]; missing: string[] }
/** `unit` ist `null`, wenn der Kurs nur ein Index ist (heute 100); `days` zählt ab `start`. */
export interface AssetOutlookView {
  id: string; name: string; note: string; group: string; monthly: boolean; currency: string; unit: string | null; price: number; start: string; days: number[]; closes: number[]; outlook: AssetForecast; buy: BuyView | null; /** Stand der jüngsten KI-Analyse; `horizons` nennt nur Zeiträume mit Korrektur. */ ai?: (AiBlend & { horizons: AssetHorizon[] | null }) | null;
}

@Injectable({ providedIn: 'root' })
export class OutlookApi {
  private readonly http = inject(HttpClient);

  board(kind: ClassId): Observable<OutlookBoard> {
    return this.http.get<OutlookBoard>(`/api/market/outlook/${kind}`);
  }

  view(kind: ClassId, id: string): Observable<AssetOutlookView> {
    return this.http.get<AssetOutlookView>(`/api/market/outlook/${kind}/${encodeURIComponent(id)}`);
  }
}
