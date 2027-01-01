import { Injectable, Signal, WritableSignal, inject, signal } from '@angular/core';
import { ChartApi } from '../api/chart-api';
import { DayRange } from './price-candles';

interface Entry { at: number; range: WritableSignal<DayRange | null> }
const MAX_AGE = 15 * 60_000;

/** Tageshoch und -tief der Coins, erst geladen, wenn jemand Kerzen ansieht, und dann für alle Schaubilder gemeinsam. */
@Injectable({ providedIn: 'root' })
export class PriceRanges {
  private readonly api = inject(ChartApi);
  private readonly known = new Map<string, Entry>();

  of(symbol: string): Signal<DayRange | null> {
    return this.entry(symbol).range;
  }

  load(symbol: string): void {
    const entry = this.entry(symbol);
    if (Date.now() - entry.at < MAX_AGE) return;
    entry.at = Date.now();
    // Ohne Antwort bleiben Kerzen aus Schlusskursen; das steht dann unter dem Schaubild.
    this.api.days(symbol).subscribe({ next: (r) => entry.range.set(r), error: () => undefined });
  }

  private entry(symbol: string): Entry {
    const entry = this.known.get(symbol) ?? { at: 0, range: signal<DayRange | null>(null) };
    this.known.set(symbol, entry);
    return entry;
  }
}
