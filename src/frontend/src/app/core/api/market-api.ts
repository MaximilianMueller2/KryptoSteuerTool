import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type MarketArea = 'investors' | 'valuation' | 'mood' | 'money' | 'economy' | 'stocks' | 'altcoins';

/** `days` sind Tage seit `MarketView.start`. */
export interface SeriesView { days: number[]; values: number[] }

/** Was Bitcoin früher in ähnlicher Lage tat; Anteile von 0 bis 1. */
export interface Evidence { days: number; upShare: number; usualShare: number; episodes: number; stable: boolean }

/** Lage zwischen bearish (-1) und bullish (1), dazu die Werte, ab denen es als bearish oder bullish gilt. */
export interface SignalScale { position: number; bad: string | null; good: string | null }

/** `value`: heutiger Wert in Kurzform. `tone`: übliche Lesart für Bitcoin, `null` nur zur Einordnung; `scale` gibt es nur mit `tone`. */
export interface MarketSignal { id: string; area: MarketArea | WorldId; name: string; value: string | null; reading: string; tone: -1 | 0 | 1 | null; scale: SignalScale | null; why: string; evidence: Evidence | null }
export interface NewsItem { title: string; url: string; source: string; atUtc: string }
export interface TreasuryList { total: number; holders: { name: string; country: string; bitcoin: number }[] }
export interface MarketSource { id: string; provider: string; website: string; checkedAtUtc: string | null; error: string | null }

/** Adressen einer Größenklasse heute und vor 30 Tagen; `to` ist `null` nach oben offen, `bitcoin` `null` ohne bekannten Bestand. */
export interface HolderClass { from: number; to: number | null; addresses: number; addressesBefore: number; bitcoin: number | null; bitcoinBefore: number | null }

export type WorldId = 'bitcoin' | 'og' | 'alts' | 'stocks' | 'commodities';

export interface AssetChange { month: number | null; quarter: number | null; year: number | null }

/**
 * Kurs mit Trend. `month`, `quarter`, `year` und `average` (Abstand zum 200-Tage-Schnitt) in Prozent; `spark`: ein Wert je Woche des letzten Jahres.
 * `monthly`: Es gibt nur einen Wert je Monat. `price` je `unit` in `currency`, `null`, wenn nur die Veränderung etwas aussagt. `high`: Abstand zum Hoch des letzten Jahres.
 * `euro`: Veränderung in Euro, damit sich Coins mit dem Rest vergleichen lassen; `null` ohne Wechselkurse.
 */
export interface MarketAsset {
  id: string; name: string; note: string; symbol: string | null; series: string | null; day: string;
  month: number | null; quarter: number | null; year: number | null; average: number; tone: -1 | 0 | 1; scale: SignalScale; spark: number[];
  group: string | null; monthly: boolean; currency: string; price: number | null; unit: string | null; high: number | null; euro: AssetChange | null;
}

/** Ein Markt der Übersicht. `score` von -1 bis 1, `null` ohne Kurse; `signals` wirken von außen auf ihn; `missing` nennt Bestandteile, zu denen gerade Kurse fehlen. */
export interface MarketWorld { id: WorldId; score: number | null; index: MarketAsset | null; assets: MarketAsset[]; signals: MarketSignal[]; missing: string[] }
export interface WorldsView { worlds: MarketWorld[]; refreshing: boolean }

/** Laufender Kurs eines Aktienmarkts oder Rohstoffs über einen Terminkontrakt. `regular`: Die Börse dazu hat gerade geöffnet. */
export interface LiveAsset { id: string; price: number | null; unit: string | null; change24h: number | null; regular: boolean; atUtc: string }
export interface LiveAssets { atUtc: string | null; assets: LiveAsset[] }

/** Verlauf eines Werts seit `start`, zum Vergleich der ganze Markt. */
export interface AssetHistory { start: string; currency: string; monthly: boolean; asset: AssetLine; compare: AssetLine | null }
export interface AssetLine { id: string; name: string; values: SeriesView }

export interface MarketView {
  start: string;
  series: Record<string, SeriesView>;
  signals: MarketSignal[];
  treasuries: TreasuryList | null;
  news: NewsItem[];
  sources: MarketSource[];
  /** Es werden gerade Daten nachgeladen. */
  refreshing: boolean;
  holders: HolderClass[];
  extremes: { day: string; isTop: boolean }[];
  halvings: string[];
  worlds: MarketWorld[];
}

/** `change` zum Ende des Vormonats, 0,1 = 10 %. */
export interface MonthReturn { year: number; month: number; change: number; running: boolean }
export interface ReturnTable { id: string; name: string; provider: string; website: string; months: MonthReturn[] }
export interface ReturnsView { tables: ReturnTable[]; refreshing: boolean }

@Injectable({ providedIn: 'root' })
export class MarketApi {
  private readonly http = inject(HttpClient);

  view(): Observable<MarketView> {
    return this.http.get<MarketView>('/api/market');
  }

  /** Nur die Lage je Markt, ohne Reihen. */
  worlds(): Observable<WorldsView> {
    return this.http.get<WorldsView>('/api/market/worlds');
  }

  /** Monatsrenditen; fehlende Reihen lädt der Server im Hintergrund nach. */
  returns(): Observable<ReturnsView> {
    return this.http.get<ReturnsView>('/api/market/returns');
  }

  /** Laufende Kurse von Aktienmärkten und Rohstoffen. */
  live(): Observable<LiveAssets> {
    return this.http.get<LiveAssets>('/api/market/live');
  }

  history(id: string): Observable<AssetHistory> {
    return this.http.get<AssetHistory>(`/api/market/assets/${encodeURIComponent(id)}/history`);
  }

  /** Stößt fällige Abrufe an und liefert sofort den bisherigen Stand. */
  refresh(): Observable<MarketView> {
    return this.http.post<MarketView>('/api/market/refresh', {});
  }
}
