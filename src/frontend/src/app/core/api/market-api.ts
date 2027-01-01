import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type MarketArea = 'investors' | 'valuation' | 'mood' | 'money' | 'economy' | 'stocks' | 'altcoins';

/** `days` sind Tage seit `MarketView.start`. */
export interface SeriesView { days: number[]; values: number[] }

/** Was Bitcoin früher in ähnlicher Lage tat; Anteile von 0 bis 1. */
export interface Evidence { days: number; upShare: number; usualShare: number; episodes: number; stable: boolean }

/** Lage zwischen negativ (-1) und positiv (1), dazu die Werte, ab denen es als negativ oder positiv gilt. */
export interface SignalScale { position: number; bad: string | null; good: string | null }

/** `value`: heutiger Wert in Kurzform. `tone`: übliche Lesart für Bitcoin, `null` nur zur Einordnung; `scale` gibt es nur mit `tone`. */
export interface MarketSignal { id: string; area: MarketArea | WorldId; name: string; value: string | null; reading: string; tone: -1 | 0 | 1 | null; scale: SignalScale | null; why: string; evidence: Evidence | null }
export interface NewsItem { title: string; url: string; source: string; atUtc: string }
export interface TreasuryList { total: number; holders: { name: string; country: string; bitcoin: number }[] }
/** `outdated`: Die Störung dauert so lange, dass Werte fehlen oder zurückliegen. `checking`: wird gerade gefragt. */
export interface MarketSource { id: string; provider: string; website: string; checkedAtUtc: string | null; error: string | null; workedAtUtc?: string | null; nextAtUtc?: string | null; outdated?: boolean; checking?: boolean }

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
  /** `extra` überschneidet sich mit anderen Werten und zählt nicht in „8 von 24“. */
  group: string | null; extra?: boolean; monthly: boolean; currency: string; price: number | null; unit: string | null; high: number | null; euro: AssetChange | null;
}

/** Ein Markt der Übersicht. `score` von -1 bis 1, `null` ohne Kurse; `signals` wirken von außen auf ihn; `missing` nennt Bestandteile, zu denen gerade Kurse fehlen; `drivers` bündelt die Signale von Aktien und Rohstoffen in vier Bereiche. */
export interface MarketWorld { id: WorldId; score: number | null; index: MarketAsset | null; assets: MarketAsset[]; signals: MarketSignal[]; missing: string[]; drivers: MarketDriver[] }
/** Bereich, der einen Markt stützt oder bremst. `position` von -1 bis 1, `null` ohne Daten; `signals` sind Kennungen; `missing` nennt fehlende Kennzahlen beim Namen. */
export interface MarketDriver { id: string; name: string; position: number | null; signals: string[]; missing: string[] }
export interface WorldsView { worlds: MarketWorld[]; refreshing: boolean }

/** Laufender Kurs eines Aktienmarkts oder Rohstoffs über einen Terminkontrakt. `regular`: Die Börse dazu hat gerade geöffnet. */
export interface LiveAsset { id: string; price: number | null; unit: string | null; change24h: number | null; regular: boolean; atUtc: string }
export interface LiveAssets { atUtc: string | null; assets: LiveAsset[] }

/** Verlauf eines Werts seit `start`, zum Vergleich der ganze Markt. */
export interface AssetHistory { start: string; currency: string; monthly: boolean; asset: AssetLine; compare: AssetLine | null }
export interface AssetLine { id: string; name: string; values: SeriesView }

/** Woher die Entwicklung eines Zeitraums kam. Die `points` aller Teile ergeben zusammen `total`; `rate` ist die Veränderung der Währung zum Euro. Alles in Prozent. */
export interface ReturnSplit { period: SplitPeriod; from: string; to: string; total: number; rate: number | null; parts: { id: SplitPart; points: number }[] }
export type SplitPeriod = 'month' | 'quarter' | 'year' | 'five';
export type SplitPart = 'price' | 'mixed' | 'payout' | 'currency' | 'earnings' | 'valuation';
/** Anteil in Prozent. */
export interface Share { name: string; weight: number }
/** Was der Fonds zu einem Markt hält. `effective`: so breit gestreut wie so viele gleich große Aktien; `top`: Anteil der zehn größten. */
export interface Composition { day: string; count: number; effective: number; top: number; largest: Share[]; sectors: Share[]; countries: Share[] }
/** Zahl zur Wirtschaft eines Landes; `change` in sechs Monaten, `months` der Verlauf der letzten drei Jahre. */
export interface CountryFigure { id: FigureId; month: string; value: number; change: number | null; months: number[] }
export type FigureId = 'li' | 'cp' | 'irlt' | 'irstci' | 'unemp';
/** Dividendenrendite in Prozent und ihr Rang unter den früheren Werten. */
export interface DividendLevel { yield: number; rank: number | null }
/** Lagerbestand gegen das Übliche; `percent` ist der Abstand. */
export interface StockLevel { day: string; value: number; average: number; percent: number; years: number }
/** Recherchierter Steckbrief; `hold`: wie man einen Rohstoff halten kann. */
export interface AssetProfile { id: string; what: string; now: string; helps: string[]; hurts: string[]; hold: string | null; sources: { title: string; url: string }[]; asOf: string }
/** Hintergrund zu einem Aktienmarkt oder Rohstoff. `payouts`: Die Quelle nennt Ausschüttungen; `figuresOf`: worauf sich die Zahlen zur Wirtschaft beziehen, falls nicht auf den Markt selbst. */
export interface AssetStory {
  id: string; name: string; class: 'Stocks' | 'Commodities'; currency: string | null; payouts: boolean; reinvested?: boolean; splits: ReturnSplit[]; composition: Composition | null;
  figuresOf: string | null; figures: CountryFigure[]; dividend: DividendLevel | null; tie: number | null; stock: StockLevel | null; profile: AssetProfile | null;
}
/** Ein Aktienmarkt im Vergleich. `rate`: Zins für zehn Jahre, `rateChange` in sechs Monaten; `tie`: Gleichlauf mit dem Weltmarkt, 1 = völlig gleich. */
export interface MarketRow { id: string; name: string; group: string; dividend: DividendLevel | null; rate: number | null; rateChange: number | null; tie: number | null }

/** Tag in Deutschland; `atUtc` fehlt, wenn die Uhrzeit nicht feststeht. */
export interface CalendarDate { day: string; atUtc: string | null }
/** Fester Termin, der Kurse bewegen kann, mit den nächsten Tagen. `assets`: Kennungen der betroffenen Werte. */
export interface EventKind { id: string; name: string; about: string; next: CalendarDate[]; assets: string[]; source: string; url: string }
/** `ended`: Termine, für die noch keine künftigen Tage bekannt sind; `asOf`: Stand der Liste. */
export interface CalendarView { kinds: EventKind[]; ended: EventKind[]; asOf: string }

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

  story(id: string): Observable<AssetStory> {
    return this.http.get<AssetStory>(`/api/market/assets/${encodeURIComponent(id)}/story`);
  }

  /** Alle Aktienmärkte nebeneinander. */
  table(): Observable<MarketRow[]> {
    return this.http.get<MarketRow[]>('/api/market/table');
  }

  /** Nächste feste Termine wie Zinsentscheide und Lagerberichte. */
  calendar(): Observable<CalendarView> {
    return this.http.get<CalendarView>('/api/market/calendar');
  }

  /** Stößt fällige Abrufe an und liefert sofort den bisherigen Stand. `again`: auch gestörte Quellen, ohne ihre Pause abzuwarten. */
  refresh(again = false): Observable<MarketView> {
    return this.http.post<MarketView>('/api/market/refresh', {}, again ? { params: { again } } : {});
  }
}
