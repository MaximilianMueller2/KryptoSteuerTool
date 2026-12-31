import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { SocialPlatform } from './social-api';

export type NewsTopic = 'Rates' | 'Conflict' | 'Law' | 'Funds' | 'Security' | 'Economy' | 'Price' | 'Other';
export type NewsTone = 'Good' | 'Bad' | 'Open';

/** Spätere Meldung eines anderen Kanals zum selben Vorgang. */
export interface NewsFollowUp { title: string; name: string; url: string; atUtc: string }

/** Meldung aus einem verfolgten Kanal; `also` nennt Kanäle mit derselben Meldung, `more`, was andere danach zum selben Vorgang meldeten. `move`: Kursbewegung seither in Prozent. `isNews` ist bei Meinungen und Werbung falsch. */
export interface NewsItem {
  title: string; text: string; name: string; handle: string; platform: SocialPlatform; url: string; atUtc: string; also: string[]; isNews: boolean; topic: NewsTopic; tone: NewsTone; coins: string[];
  move: { symbol: string; percent: number } | null;
  more: NewsFollowUp[];
}
/** Bewegung in 24 Stunden und was früher auf ähnliche folgte; `cases` 0 heißt gewöhnlich. `up` und `usual` sind Anteile. */
export interface Reaction { symbol: string; percent: number; usual: number; from: number; cases: number; after: { days: number; up: number; usual: number }[] }
export interface NewsView {
  /** Letzte drei Tage, neueste zuerst. */
  items: NewsItem[];
  balance: { good: number; bad: number; open: number };
  record: { since: string | null; days: number; cases: number; hits: number; needed: number };
  reaction: Reaction | null;
  checkedAtUtc: string | null;
  error: string | null;
  refreshing: boolean;
}

@Injectable({ providedIn: 'root' })
export class NewsApi {
  private readonly http = inject(HttpClient);

  /** Antwortet sofort; neue Meldungen und Kurse kommen im Hintergrund, solange `refreshing` gilt. */
  view(symbol: string): Observable<NewsView> {
    return this.http.get<NewsView>(`/api/news/${symbol}`);
  }
}
