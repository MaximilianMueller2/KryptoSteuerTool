import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Aktuelle Euro-Kurse; `atUtc` ist `null`, wenn die Börsen nicht erreichbar sind. Coins ohne Kurs fehlen. */
export interface LivePrices { atUtc: string | null; eurPrices: Record<string, number> }

/** Abstand der Kursabfragen im Cockpit und bei den Konten. */
export const LIVE_MS = 3_000;

@Injectable({ providedIn: 'root' })
export class LivePricesApi {
  private readonly http = inject(HttpClient);

  /** Ohne Coins gibt es nichts zu fragen. */
  get(symbols: Iterable<string>): Observable<LivePrices> | null {
    const wanted = [...new Set(symbols)].filter((s) => s !== 'EUR').sort();
    return wanted.length ? this.http.get<LivePrices>('/api/prices/live', { params: { symbols: wanted.join(',') } }) : null;
  }
}
