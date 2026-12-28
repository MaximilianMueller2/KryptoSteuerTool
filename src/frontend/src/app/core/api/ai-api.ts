import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type AiProviderId = 'claude' | 'gemini';
export interface AiProvider { id: AiProviderId; name: string; hasKey: boolean }
export interface AiModel { id: string; name: string }

/** Kurs nach 90 Tagen: mehr als 10 % höher, dazwischen oder mehr als 10 % tiefer. */
export type AiDirection = 'up' | 'sideways' | 'down';
export interface AiScenario { direction: AiDirection; probability: number; reason: string; trigger: string }
export interface AiDriver { topic: string; effect: 'good' | 'neutral' | 'bad'; text: string }
/** Zu 80 % liegt der Kurs zwischen `low` und `high`, in USD. */
export interface AiRange { days: number; low: number; middle: number; high: number; reason: string | null }
export interface AiCorrection { topic: string; app: string; ai: string; reason: string }
export type AiVerdict = 'supports' | 'open' | 'doubts';
export interface AiSignal { name: string; timeframe: string; verdict: AiVerdict; reason: string }
/** Kursbereich, in dem nach Ansicht der KI mehrere Stützen zusammenfallen. */
export interface AiZone { low: number; high: number; reason: string }
/** Themen, die die App nicht messen kann und die KI deshalb jedes Mal nachsieht. */
export type AiTopic = 'policy' | 'data' | 'liquidity' | 'budget' | 'etf' | 'derivatives' | 'regulation' | 'geopolitics' | 'companies' | 'technology' | 'systemic' | 'sentiment';
/** `unknown`: nichts Belegtes gefunden. `term`: wirkt Wochen oder Monate. */
export interface AiFactor { topic: AiTopic; effect: 'good' | 'neutral' | 'bad' | 'unknown'; term: 'short' | 'long'; text: string; url: string | null }
/** Ereignis eines anderen Coins der Prognose, immer mit geprüfter Adresse. */
export interface AiCoinNote { symbol: string; effect: 'good' | 'neutral' | 'bad'; text: string; url: string }
export interface AiReport {
  summary: string;
  scenarios: AiScenario[];
  drivers: AiDriver[];
  chart: string;
  risks: string[];
  events: { when: string; what: string }[];
  /** `url` nur, wenn die Adresse in den Suchtreffern der KI oder unter den mitgegebenen Beiträgen vorkam. */
  news: { text: string; url: string | null }[];
  /** Alles Folgende fehlt bei Analysen aus früheren Versionen. */
  ranges: AiRange[] | null;
  corrections: AiCorrection[] | null;
  signals: AiSignal[] | null;
  zones: AiZone[] | null;
  factors?: AiFactor[] | null;
  coins?: AiCoinNote[] | null;
}
export interface AiSource { title: string; url: string }
/** Kurs am Ende eines Zeitraums und welche der beiden Spannen ihn enthielt. */
export interface AiCheck { days: number; price: number; aiInside: boolean; appInside: boolean }
export interface AiAnalysis {
  id: string;
  createdAtUtc: string;
  provider: AiProviderId;
  model: string;
  day: string;
  price: number;
  /** `null`, wenn der Preis des Anbieters nicht bekannt ist. */
  costUsd: number | null;
  usage: { input: number; output: number; searches: number } | null;
  report: AiReport;
  /** Wahrscheinlichkeiten allein aus der Rechnung der App, Anteile von 0 bis 1. */
  base: Record<AiDirection, number>;
  /** Spannen der App zum Zeitpunkt der Analyse. */
  appRanges: AiRange[];
  checks: AiCheck[];
  /** Was nach 90 Tagen geschah; `null`, solange sie laufen. */
  outcome: { direction: AiDirection; change: number } | null;
  sources: AiSource[];
  queries: string[];
  /** So viele Beiträge von X gingen mit. */
  posts: number;
}
/** Bilanz über alle abgelaufenen Spannen eines Anbieters, neben der Rechnung der App; Fehler als Anteil. */
export interface AiRecord { provider: AiProviderId; checks: number; aiInside: number; appInside: number; aiError: number; appError: number }
/** Von selbst erneuern: nie, wenn die letzte Analyse überholt ist, oder täglich; jeweils nur beim Öffnen der Prognose. */
export type AiRenewal = 'Off' | 'Stale' | 'Daily';
/** `posts`: So viele Beiträge von X könnten mitgehen; `null`, wenn X nicht verbunden ist. */
export interface AiView { providers: AiProvider[]; posts: number | null; running: boolean; error: string | null; analyses: AiAnalysis[]; records: AiRecord[]; renewal: AiRenewal }
export interface AiInput { instructions: string; input: string }

@Injectable({ providedIn: 'root' })
export class AiApi {
  private readonly http = inject(HttpClient);

  view(): Observable<AiView> {
    return this.http.get<AiView>('/api/ai');
  }

  saveKey(provider: AiProviderId, key: string): Observable<unknown> {
    return this.http.put(`/api/ai/${provider}/key`, { key });
  }

  removeKey(provider: AiProviderId): Observable<unknown> {
    return this.http.delete(`/api/ai/${provider}/key`);
  }

  /** Modelle, die der hinterlegte Schlüssel nutzen kann, das empfohlene zuerst. */
  models(provider: AiProviderId): Observable<AiModel[]> {
    return this.http.get<AiModel[]>(`/api/ai/${provider}/models`);
  }

  /** Genau der Text, der an die KI ginge; `null` ohne genügend Kurse. */
  input(provider: AiProviderId, posts: boolean): Observable<AiInput | null> {
    return this.http.get<AiInput | null>('/api/ai/input', { params: { provider, posts } });
  }

  /** `model` ist leer für das empfohlene. */
  start(provider: AiProviderId, model: string, posts: boolean): Observable<unknown> {
    return this.http.post('/api/ai/analyses', { provider, model, posts });
  }

  saveRenewal(renewal: AiRenewal, provider: AiProviderId, model: string, posts: boolean): Observable<unknown> {
    return this.http.put('/api/ai/renewal', { renewal, provider, model, posts });
  }

  /** Startet eine Analyse, falls die Einstellung es erlaubt und eine fällig ist. */
  renew(): Observable<{ started: boolean }> {
    return this.http.post<{ started: boolean }>('/api/ai/renew', null);
  }

  remove(id: string): Observable<unknown> {
    return this.http.delete(`/api/ai/analyses/${id}`);
  }
}
