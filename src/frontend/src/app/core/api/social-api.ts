import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type SocialPlatform = 'X' | 'Telegram';
export interface SocialPost { platform: SocialPlatform; handle: string; name: string; atUtc: string; text: string; url: string }
export interface SocialAccount { platform: SocialPlatform; handle: string; name: string | null; checkedAtUtc: string | null; error: string | null }
export interface SocialView {
  /** Schlüssel für X gespeichert; Telegram braucht keinen. */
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

/** Beiträge ausgewählter Konten auf X und Kanäle auf Telegram. */
@Injectable({ providedIn: 'root' })
export class SocialApi {
  private readonly http = inject(HttpClient);

  /** Holt neue Beiträge, von Telegram höchstens alle 5 Minuten, von X alle 30 Minuten und nur mit Schlüssel. */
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

  addAccount(platform: SocialPlatform, handle: string): Observable<unknown> {
    return this.http.post('/api/social/accounts', { platform, handle });
  }

  removeAccount(platform: SocialPlatform, handle: string): Observable<unknown> {
    return this.http.delete(`/api/social/accounts/${platform}/${handle}`);
  }
}
