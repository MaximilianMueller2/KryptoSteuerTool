import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type DataGroup = 'Accounts' | 'Files' | 'Bookings' | 'Bank' | 'Tax' | 'Finance' | 'Wealth' | 'Access' | 'Ai';
export interface StoredGroup { group: DataGroup; count: number; encrypted: boolean }
/** Zugang eines Kontos, ohne den Schlüssel. */
export interface StoredAccess { accountId: string; account: string; provider: string; sinceUtc: string; lastUsedUtc: string | null }
/** `services`: Dienste mit hinterlegtem Schlüssel oder Adresse; `aiConsent` ist `null`, solange Finanzfragen an eine KI ausgeschaltet sind. */
export interface PrivacyView { stored: StoredGroup[]; accesses: StoredAccess[]; services: string[]; aiConsent: { provider: string; givenAtUtc: string } | null }

/** Auskunft, Widerruf und Löschung für die ganze App. */
@Injectable({ providedIn: 'root' })
export class PrivacyApi {
  private readonly http = inject(HttpClient);
  readonly exportUrl = '/api/privacy/export';

  get(): Observable<PrivacyView> {
    return this.http.get<PrivacyView>('/api/privacy');
  }

  revoke(): Observable<PrivacyView> {
    return this.http.post<PrivacyView>('/api/privacy/revoke', null);
  }

  erase(confirmation: string): Observable<void> {
    return this.http.post<void>('/api/privacy/erase', { confirmation });
  }
}
