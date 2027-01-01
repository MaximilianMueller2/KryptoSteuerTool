import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';

/** So nennt sich FRED in den Quellenangaben. */
export const FRED = 'FRED, Federal Reserve Bank of St. Louis';

export interface FredStatus {
  hasKey: boolean;
  /** FRED hat den gespeicherten Schlüssel zuletzt abgelehnt. */
  rejected: boolean;
  /** Ohne Schlüssel: nächster Versuch nach einer Sperre. */
  retryAtUtc: string | null;
}

/** Zugang zu den Daten der US-Notenbank. */
@Injectable({ providedIn: 'root' })
export class FredApi {
  private readonly http = inject(HttpClient);

  /** Letzter bekannter Stand, für alle Stellen derselbe. */
  readonly state = signal<FredStatus | null>(null);

  status(): Observable<FredStatus> {
    return this.http.get<FredStatus>('/api/fred').pipe(tap((s) => this.state.set(s)));
  }

  saveKey(key: string): Observable<unknown> {
    return this.http.put('/api/fred/key', { key });
  }

  removeKey(): Observable<unknown> {
    return this.http.delete('/api/fred/key');
  }
}
