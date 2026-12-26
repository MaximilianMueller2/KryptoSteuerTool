import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Kurs nach 90 Tagen: mehr als 10 % höher, dazwischen oder mehr als 10 % tiefer. */
export type AiDirection = 'up' | 'sideways' | 'down';
export interface AiScenario { direction: AiDirection; probability: number; reason: string; trigger: string }
export interface AiDriver { topic: string; effect: 'good' | 'neutral' | 'bad'; text: string }
export interface AiReport {
  summary: string;
  scenarios: AiScenario[];
  drivers: AiDriver[];
  chart: string;
  risks: string[];
  events: { when: string; what: string }[];
  /** `url` nur, wenn die Adresse in den Suchtreffern der KI vorkam. */
  news: { text: string; url: string | null }[];
}
export interface AiAnalysis {
  id: string;
  createdAtUtc: string;
  model: string;
  day: string;
  price: number;
  costUsd: number;
  report: AiReport;
  /** Wahrscheinlichkeiten allein aus der Kursschwankung, Anteile von 0 bis 1. */
  base: Record<AiDirection, number>;
  /** Was nach 90 Tagen geschah; `null`, solange sie laufen. */
  outcome: { direction: AiDirection; change: number } | null;
}
export interface AiView { hasKey: boolean; running: boolean; error: string | null; analyses: AiAnalysis[] }
export interface AiInput { instructions: string; input: string }

@Injectable({ providedIn: 'root' })
export class AiApi {
  private readonly http = inject(HttpClient);

  view(): Observable<AiView> {
    return this.http.get<AiView>('/api/ai');
  }

  saveKey(key: string): Observable<unknown> {
    return this.http.put('/api/ai/key', { key });
  }

  removeKey(): Observable<unknown> {
    return this.http.delete('/api/ai/key');
  }

  /** Genau der Text, der an die KI ginge; `null` ohne genügend Kurse. */
  input(): Observable<AiInput | null> {
    return this.http.get<AiInput | null>('/api/ai/input');
  }

  start(): Observable<unknown> {
    return this.http.post('/api/ai/analyses', {});
  }

  remove(id: string): Observable<unknown> {
    return this.http.delete(`/api/ai/analyses/${id}`);
  }
}
