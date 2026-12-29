import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type { AiProvider, AiProviderId } from './ai-api';

/** Einwilligung in das Senden gerundeter Zahlen an genau diesen Anbieter; `wealth`: auch das Vermögen nach Arten. */
export interface AiConsent { provider: AiProviderId; version: number; givenAtUtc: string; wealth: boolean }
/** `unproven`: Beträge, die weder in den Daten noch in der Frage stehen; `sent`: die Daten, die mitgingen. */
export interface MoneyAnswer {
  id: string; atUtc: string; provider: AiProviderId; model: string; question: string; answer: string; steps: string[]; missing: string | null; unproven: string[]; costUsd: number | null; sent: string;
}
/** `consent` ist `null`, solange die Funktion aus ist; `terms`: Fassung des Einwilligungstextes; `answers`: neueste zuerst. */
export interface MoneyAiView { providers: AiProvider[]; terms: number; consent: AiConsent | null; running: boolean; error: string | null; answers: MoneyAnswer[] }
/** `mark` geht mit der Frage zurück: Gesendet wird nur, was hier zu sehen war. */
export interface MoneyAiInput { instructions: string; data: string; mark: string; refreshing: boolean }

/** Fragen an die KI zu den eigenen Finanzen. Ausgeschaltet, bis der Nutzer einwilligt. */
@Injectable({ providedIn: 'root' })
export class MoneyAiApi {
  private readonly http = inject(HttpClient);

  get(): Observable<MoneyAiView> {
    return this.http.get<MoneyAiView>('/api/finance/ai');
  }

  /** Genau der Text, der hinausginge; das Ansehen sendet nichts. `null` ohne Bankumsätze. */
  input(wealth: boolean): Observable<MoneyAiInput | null> {
    return this.http.get<MoneyAiInput | null>('/api/finance/ai/input', { params: { wealth } });
  }

  /** Nur nach einem Häkchen des Nutzers aufrufen. */
  agree(provider: AiProviderId, terms: number, wealth: boolean): Observable<unknown> {
    return this.http.put('/api/finance/ai/consent', { provider, terms, wealth, agreed: true });
  }

  revoke(): Observable<unknown> {
    return this.http.delete('/api/finance/ai/consent');
  }

  ask(question: string, mark: string): Observable<unknown> {
    return this.http.post('/api/finance/ai/questions', { question, mark });
  }

  /** Ohne `id` alle. */
  remove(id?: string): Observable<unknown> {
    return this.http.delete('/api/finance/ai/answers' + (id ? `/${id}` : ''));
  }
}
