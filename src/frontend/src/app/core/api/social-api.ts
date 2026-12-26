import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface SocialPost { handle: string; name: string; atUtc: string; text: string; url: string }
export interface SocialAccount { handle: string; name: string | null; checkedAtUtc: string | null; error: string | null }
export interface SocialView {
  hasKey: boolean;
  accounts: SocialAccount[];
  posts: SocialPost[];
  /** Höchstzahl gelesener Beiträge je Tag. */
  dailyPosts: number;
  readToday: number;
  readMonth: number;
  /** Geschätzte Kosten der letzten 30 Tage und angenommener Preis je Beitrag. */
  costUsd: number;
  postUsd: number;
  error: string | null;
}

/** Beiträge ausgewählter Konten auf X. */
@Injectable({ providedIn: 'root' })
export class SocialApi {
  private readonly http = inject(HttpClient);

  /** Holt neue Beiträge, je Konto höchstens alle 30 Minuten; ohne Schlüssel nur den gespeicherten Stand. */
  refresh(): Observable<SocialView> {
    return this.http.post<SocialView>('/api/social/refresh', {});
  }

  saveKey(key: string): Observable<unknown> {
    return this.http.put('/api/social/key', { key });
  }

  removeKey(): Observable<unknown> {
    return this.http.delete('/api/social/key');
  }

  setDailyPosts(dailyPosts: number): Observable<unknown> {
    return this.http.put('/api/social/settings', { dailyPosts });
  }

  addAccount(handle: string): Observable<unknown> {
    return this.http.post('/api/social/accounts', { handle });
  }

  removeAccount(handle: string): Observable<unknown> {
    return this.http.delete(`/api/social/accounts/${handle}`);
  }
}
