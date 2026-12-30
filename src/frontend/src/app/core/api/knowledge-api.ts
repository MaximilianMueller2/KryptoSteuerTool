import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Weltweit gestreute Aktien in Euro. `growth` und `swing` im Jahr (0,06 = 6 %); `worst`: größter Rückschlag, `back` ist `null`, solange er nicht aufgeholt ist; `inflation` in Prozent im Jahr. */
export interface LongRun { from: string; to: string; months: number; growth: number; swing: number; worst: { peak: string; low: string; fall: number; back: string | null }; inflation: number | null }
/** Anteile, zusammen 1. */
export interface MixWeights { stocks: number; bonds: number; cash: number; gold: number }
/** Gemessene Geschichte eines festen Beispiels. `losses`: so oft stand nach 1, 3, 5 und 10 Jahren weniger da; `oneOff`: einmal gegen zwölf Raten nach einem Jahr; `path`: Wert an jedem Monatsende, der erste ist 1. */
export interface MixRecord { weights: MixWeights; growth: number; swing: number; fall: number; losses: number[]; oneOff: { better: number; worstNow: number; worstSplit: number }; path: number[] }
export interface MixesView { from: string; to: string; months: number; mixes: MixRecord[] }
export interface KnowledgeView { world: LongRun; mixes: MixesView }

/** Allgemeines Wissen über Geldanlage, für jeden Leser gleich. Hier gehen nie eigene Daten ein und keine hinaus. */
@Injectable({ providedIn: 'root' })
export class KnowledgeApi {
  private readonly http = inject(HttpClient);

  /** `null`, solange Kursreihen noch geladen werden. */
  get(): Observable<KnowledgeView | null> {
    return this.http.get<KnowledgeView | null>('/api/market/knowledge');
  }
}
