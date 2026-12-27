import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type CoinGroup = 'Money' | 'Platform' | 'Finance' | 'Infrastructure' | 'Meme' | 'Stable';
export type CoinAspect = 'Use' | 'Economy' | 'Speed' | 'Security' | 'Uptime' | 'Quantum' | 'Established';

/** `value`: 1 (schwach) bis 5 (stark), `null` ohne belastbare Quelle. */
export interface CoinRating { aspect: CoinAspect; value: number | null }
export interface CoinScore extends CoinRating { why: string }

/** Laufend aktuelle Zahlen; fehlende Werte sind `null`, nie 0. Veränderungen und `fromHigh` in Prozent. */
export interface CoinFacts {
  priceEur: number;
  marketCapEur: number | null;
  rank: number | null;
  volumeEur: number | null;
  change24h: number | null;
  change1y: number | null;
  fromHigh: number | null;
  highOn: string | null;
  circulating: number | null;
  totalSupply: number | null;
  /** `null` auch, wenn es keine Obergrenze gibt. */
  maxSupply: number | null;
  atUtc: string;
}

export interface CoinCard { symbol: string; name: string; aliases: string[]; group: CoinGroup; since: number; summary: string; scores: CoinRating[]; facts: CoinFacts | null }

export interface CoinProfile {
  symbol: string;
  name: string;
  aliases: string[];
  group: CoinGroup;
  since: number;
  summary: string;
  what: string;
  who: string;
  vision: string;
  world: string;
  now: string;
  next: string;
  improve: string;
  strengths: string[];
  risks: string[];
  scores: CoinScore[];
  sources: { title: string; url: string }[];
  /** Stand der Recherche. */
  asOf: string;
}

/** Ersatz für Coins ohne eigenen Steckbrief, unverändert von CoinGecko. */
export interface CoinBrief { name: string; about: string | null; categories: string[]; website: string | null; since: number | null }

export interface CoinSheet { symbol: string; profile: CoinProfile | null; brief: CoinBrief | null; facts: CoinFacts | null }

@Injectable({ providedIn: 'root' })
export class CoinsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<CoinCard[]> {
    return this.http.get<CoinCard[]>('/api/coins');
  }

  get(symbol: string): Observable<CoinSheet> {
    return this.http.get<CoinSheet>(`/api/coins/${encodeURIComponent(symbol)}`);
  }
}
