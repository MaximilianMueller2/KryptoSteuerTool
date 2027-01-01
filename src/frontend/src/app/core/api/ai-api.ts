import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { ClassId } from '../navigation/areas';

/** Gefragt wird nur Gemini; `claude` steht noch an Analysen und Schlüsseln aus der Zeit vor #171. */
export type AiProviderId = 'claude' | 'gemini';
export const AI_NAMES: Record<AiProviderId, string> = { claude: 'Claude', gemini: 'Gemini' };
/** `retired`: Diesen Anbieter nutzt die App nicht mehr, sein Schlüssel lässt sich nur noch entfernen. */
export interface AiProvider { id: AiProviderId; name: string; hasKey: boolean; retired?: boolean }
export interface AiModel { id: string; name: string }
/** Verbrauch in Token; `cached` ist der Teil von `input`, der aus dem Zwischenspeicher des Anbieters kam und nur einen Bruchteil kostet. */
export interface AiUsage { input: number; output: number; searches: number; cached?: number }
/** `equities`: einzelne Aktien, `stocks`: ganze Aktienmärkte. */
export type AiKind = ClassId | 'equities';
/** Aktienmarkt, Rohstoff oder Aktie, um die es geht; ohne Angabe Bitcoin. */
export interface AiTarget { kind: AiKind; id: string; name: string }

/** Kurs nach 90 Tagen: mehr als 10 % höher, dazwischen oder mehr als 10 % tiefer. */
export type AiDirection = 'up' | 'sideways' | 'down';
export interface AiScenario { direction: AiDirection; probability: number; reason: string; trigger: string }
export interface AiDriver { topic: string; effect: 'good' | 'neutral' | 'bad'; text: string }
/** Zu 80 % liegt der Kurs zwischen `low` und `high`: bei Bitcoin in USD, sonst gemessen am Kurs bei der Analyse (100). */
export interface AiRange { days: number; low: number; middle: number; high: number; reason: string | null }
export interface AiCorrection { topic: string; app: string; ai: string; reason: string }
export type AiVerdict = 'supports' | 'open' | 'doubts';
export interface AiSignal { name: string; timeframe: string; verdict: AiVerdict; reason: string }
/** Kursbereich, in dem nach Ansicht der KI mehrere Stützen zusammenfallen. */
export interface AiZone { low: number; high: number; reason: string }
/** Themen, die die App nicht messen kann und die KI deshalb jedes Mal nachsieht. */
export type AiTopic =
  | 'policy' | 'data' | 'liquidity' | 'budget' | 'etf' | 'derivatives' | 'regulation' | 'geopolitics' | 'companies' | 'technology' | 'systemic' | 'sentiment'
  | 'earnings' | 'valuation' | 'trade' | 'politics' | 'currency' | 'flows'
  | 'supply' | 'costs' | 'curve' | 'inventories' | 'china' | 'weather' | 'shipping' | 'dollar' | 'centralbanks' | 'speculators'
  | 'results' | 'estimates' | 'customers' | 'industry' | 'position' | 'state' | 'capital' | 'management';
/** `unknown`: nichts Belegtes gefunden. `term`: wirkt Wochen oder Monate. */
export interface AiFactor { topic: AiTopic; effect: 'good' | 'neutral' | 'bad' | 'unknown'; term: 'short' | 'long'; text: string; url: string | null }
/** Ereignis eines anderen Coins der Prognose, immer mit geprüfter Adresse. */
export interface AiCoinNote { symbol: string; effect: 'good' | 'neutral' | 'bad'; text: string; url: string }
export interface AiReport {
  summary: string;
  /** Szenarien, Einflüsse, Zonen und Coins gibt es nur bei Bitcoin. */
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
  /** Nur bei einzelnen Aktien: was hinter auffälligen Tagen stand, immer mit geprüfter Adresse. */
  moves?: { day: string; text: string; url: string }[] | null;
  /** Nur bei einzelnen Aktien: verbreitete Meldungen, die die KI bewusst nicht zählen ließ. */
  noise?: string[] | null;
}
export interface AiSource { title: string; url: string }
/** Kurs am Ende eines Zeitraums und welche der beiden Spannen ihn enthielt. */
export interface AiCheck { days: number; price: number; aiInside: boolean; appInside: boolean }
export interface AiAnalysis {
  id: string;
  /** Klasse des Werts. */
  kind: AiKind;
  createdAtUtc: string;
  provider: AiProviderId;
  model: string;
  day: string;
  price: number;
  /** `null`, wenn der Preis des Anbieters nicht bekannt ist. */
  costUsd: number | null;
  usage: AiUsage | null;
  report: AiReport;
  /** Wahrscheinlichkeiten allein aus der Rechnung der App, Anteile von 0 bis 1; nur bei Bitcoin. */
  base: Record<AiDirection, number> | null;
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
/** Bilanz über alle abgelaufenen Spannen eines Anbieters in einer Klasse, neben der Rechnung der App; Fehler als Anteil. */
export interface AiRecord { provider: AiProviderId; checks: number; aiInside: number; appInside: number; aiError: number; appError: number }
/** Von selbst erneuern: nie, wenn die letzte Analyse überholt ist, oder täglich; jeweils nur beim Öffnen der Prognose. */
export type AiRenewal = 'Off' | 'Stale' | 'Daily';
/** `posts`: So viele Beiträge von X könnten mitgehen; `null`, wenn X nicht verbunden ist oder hier nicht mitgeht. `busy`: Name eines anderen Werts, der gerade geprüft wird. */
export interface AiView { providers: AiProvider[]; posts: number | null; running: boolean; busy: string | null; error: string | null; analyses: AiAnalysis[]; records: AiRecord[]; renewal: AiRenewal }
export interface AiInput { instructions: string; input: string }

@Injectable({ providedIn: 'root' })
export class AiApi {
  private readonly http = inject(HttpClient);

  view(target: AiTarget | null = null): Observable<AiView> {
    return this.http.get<AiView>('/api/ai', { params: about(target) });
  }

  /** Ob ein Schlüssel hinterlegt ist. */
  providers(): Observable<AiProvider[]> {
    return this.http.get<AiProvider[]>('/api/ai/providers');
  }

  saveKey(key: string): Observable<unknown> {
    return this.http.put('/api/ai/gemini/key', { key });
  }

  removeKey(provider: AiProviderId): Observable<unknown> {
    return this.http.delete(`/api/ai/${provider}/key`);
  }

  /** Modelle, die der hinterlegte Schlüssel nutzen kann, das empfohlene zuerst. */
  models(provider: AiProviderId): Observable<AiModel[]> {
    return this.http.get<AiModel[]>(`/api/ai/${provider}/models`);
  }

  /** Genau der Text, der an die KI ginge; `null` ohne genügend Kurse. */
  input(target: AiTarget | null, provider: AiProviderId, posts: boolean): Observable<AiInput | null> {
    return this.http.get<AiInput | null>('/api/ai/input', { params: { provider, posts, ...about(target) } });
  }

  /** `model` ist leer für das empfohlene. */
  start(target: AiTarget | null, provider: AiProviderId, model: string, posts: boolean): Observable<unknown> {
    return this.http.post('/api/ai/analyses', { provider, model, posts, ...about(target) });
  }

  saveRenewal(target: AiTarget | null, renewal: AiRenewal, provider: AiProviderId, model: string, posts: boolean): Observable<unknown> {
    return this.http.put('/api/ai/renewal', { renewal, provider, model, posts, ...about(target) });
  }

  /** Startet eine Analyse, falls die Einstellung es erlaubt und eine fällig ist. */
  renew(target: AiTarget | null): Observable<{ started: boolean }> {
    return this.http.post<{ started: boolean }>('/api/ai/renew', null, { params: about(target) });
  }

  remove(id: string): Observable<unknown> {
    return this.http.delete(`/api/ai/analyses/${id}`);
  }
}

const about = (target: AiTarget | null): { kind?: string; id?: string } => (target ? { kind: target.kind, id: target.id } : {});
