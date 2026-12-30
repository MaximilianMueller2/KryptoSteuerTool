import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AiInput, AiProvider, AiProviderId, AiSource, AiUsage } from './ai-api';

/** Stufe des Tachos, gemessen am Üblichen. */
export type RiskLevel = 'Calm' | 'Usual' | 'Raised' | 'High';
export type RiskArea = 'credit' | 'valuation' | 'stress' | 'banks' | 'state' | 'economy' | 'world' | 'investors';

/** Was nach den Monaten geschah, in denen ein Anzeichen anschlug; `after` und `else` sind Anteile mit Absturz binnen eines Jahres. `steady`: Es half in beiden Hälften der Zeit. */
export interface SignRecord { since: number; months: number; phases: number; after: number; else: number; steady: boolean }
/** `limit`: ab wann es anschlägt. `close`: schlägt nicht an, steht aber kurz davor. */
export interface RiskSign { id: string; area: RiskArea; name: string; value: string; limit: string; active: boolean; close: boolean; reading: string; why: string; record: SignRecord | null }
/** Was früher geschah, wenn so viele Zeichen anschlugen. */
export interface RiskStep { count: number; months: number; phases: number; share: number | null; chance: number }
/** `before`: Zeichen in den drei Monaten bis zum Hoch. `warned`: erster Monat mit mindestens zwei Zeichen, `lost`: was dann schon verloren war. */
export interface PastCrash { peak: string; trough: string; depth: number; before: number; chance: number | null; warned: string | null; lost: number | null }
/** `skill`: Um diesen Anteil war der Fehler kleiner als beim bloßen Durchschnitt. */
export interface RiskRecord { since: number; months: number; skill: number; alarms: number; alarmsRight: number }
/** Stufe des Frühwarn-Scores. */
export type WarningLevel = 'Normal' | 'Raised' | 'Critical';
/** `active` von `known` Zeichen des Bereichs schlagen an. */
export interface WarningArea { id: RiskArea; active: number; known: number }
/** Was früher geschah, solange der Score in dieser Stufe stand; `followed`: so vielen Phasen folgte ein Absturz. */
export interface WarningStep { level: WarningLevel; from: number; to: number; months: number; phases: number; followed: number; share: number | null }
/** Stand `before` Monate vor einem Hoch. `areas`: Anteil der Zeichen, die anschlugen; `null` ohne Daten. */
export interface WarningMoment { before: number; score: number | null; areas: Record<string, number | null>; signs: Record<string, boolean | null> }
export interface WarningCrisis { peak: string; depth: number; moments: WarningMoment[] }
export interface WarningCombo {
  id: string; name: string; why: string; sides: { name: string; active: boolean | null }[]; active: boolean | null; since: number; phases: number; followed: number; after: number | null; else: number | null;
}
/** Frühwarn-Score von 0 bis 100 über acht Bereiche. `fresh` und `gone`: Zeichen, die in drei Monaten dazukamen oder verstummten. */
export interface WarningScore {
  value: number; level: WarningLevel; earlier: number | null; fresh: string[]; gone: string[]; areas: WarningArea[]; steps: WarningStep[]; crises: WarningCrisis[]; today: WarningMoment; combos: WarningCombo[];
  history: { start: string; days: number[]; chances: number[] };
}
/** Was ein Absturz mit verschiedenen Anlagen machte, vom Hoch bis zum Tief der US-Aktien. `peak: null` ist der gedachte Schock mit der schlimmsten Zeit jeder Anlage. */
export interface StressCase { peak: string | null; fall: number; recovery: number | null; shares: number; bonds: number | null; gold: number | null; oil: number | null }

export interface CrashResult {
  day: string; chance: number; usual: number; active: number; signs: RiskSign[]; context: RiskSign[]; steps: RiskStep[]; crashes: PastCrash[]; record: RiskRecord;
  history: { start: string; days: number[]; chances: number[] }; missing: string[]; warning: WarningScore | null; stress: StressCase[];
}

export type RiskTopic = 'war' | 'taiwan' | 'trade' | 'energy' | 'supply' | 'rates' | 'debt' | 'banks' | 'private' | 'bubble' | 'plumbing' | 'politics' | 'pandemic' | 'cyber' | 'nature';
/** Gefahr aus Sicht der KI: `probability`, dass sie eintritt, und `crash`, dass Aktien dann abstürzen, beides in Prozent. */
export interface RiskScenario { topic: RiskTopic; probability: number; crash: number; trend: 'rising' | 'steady' | 'falling' | 'unknown'; text: string; threat: string; sign: string; url: string | null }
/** Messwert ohne freie Reihe, von der KI nachgesehen. */
export interface RiskGauge { id: string; value: string; when: string; stress: 'calm' | 'raised' | 'high' | 'unknown'; text: string; url: string | null }
/** `gauges` fehlt bei älteren Prüfungen. */
export interface RiskReport { summary: string; probability: number; reason: string; against: string; scenarios: RiskScenario[]; dates: { when: string; what: string; url: string | null }[]; gauges: RiskGauge[] | null }
/** `crashed`: Kam danach binnen eines Jahres ein Absturz? `null`, solange das offen ist. */
export interface RiskReview {
  id: string; createdAtUtc: string; provider: AiProviderId; model: string; costUsd: number | null; usage: AiUsage | null; chance: number; appChance: number; report: RiskReport;
  sources: AiSource[]; queries: string[]; crashed: boolean | null;
}
/** Zählt die jüngste Prüfung noch? `Moved`: Die Kurse haben sich seitdem stark bewegt. */
export type ReviewState = 'Active' | 'Old' | 'Moved';
export interface RiskAi { providers: AiProvider[]; running: boolean; error: string | null; weekly: boolean; state: ReviewState | null; weight: number; endsAtUtc: string | null; reviews: RiskReview[] }
/** `chance`: Stand des Tachos samt KI; `app`: nur die Rechnung der App. */
export interface RiskView { chance: number | null; level: RiskLevel | null; app: CrashResult | null; ai: RiskAi; refreshing: boolean }

/** Black-Swan-Barometer: Chance eines Absturzes der Aktienmärkte. */
@Injectable({ providedIn: 'root' })
export class RiskApi {
  private readonly http = inject(HttpClient);

  view(): Observable<RiskView> {
    return this.http.get<RiskView>('/api/risk');
  }

  /** Genau der Text, der an die KI ginge; `null` ohne genügend Daten. */
  input(provider: AiProviderId): Observable<AiInput | null> {
    return this.http.get<AiInput | null>('/api/risk/input', { params: { provider } });
  }

  start(provider: AiProviderId): Observable<unknown> {
    return this.http.post('/api/risk/reviews', { provider });
  }

  remove(id: string): Observable<unknown> {
    return this.http.delete(`/api/risk/reviews/${id}`);
  }

  saveWeekly(weekly: boolean, provider: AiProviderId): Observable<unknown> {
    return this.http.put('/api/risk/settings', { weekly, provider });
  }

  /** Startet eine Prüfung, falls die Einstellung es erlaubt und eine fällig ist. */
  renew(): Observable<{ started: boolean }> {
    return this.http.post<{ started: boolean }>('/api/risk/renew', null);
  }
}
