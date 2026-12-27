import { Injectable, signal } from '@angular/core';
import { CoinAspect, CoinGroup } from '../../core/api/coins-api';

export type CoinShow = 'all' | 'held' | 'old' | 'new';

/** Auswahl in der Coin-Übersicht; sie bleibt stehen, wenn man einen Coin öffnet und zurückkommt. */
@Injectable({ providedIn: 'root' })
export class CoinFilter {
  readonly show = signal<CoinShow>('all');
  readonly group = signal<CoinGroup | null>(null);
  readonly wanted = signal<CoinAspect[]>([]);
  readonly search = signal('');
}
