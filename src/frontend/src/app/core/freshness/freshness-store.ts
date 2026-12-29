import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Observable, map } from 'rxjs';
import { KsApi } from '../api/ks-api';
import { AccountLedgerStatus } from '../api/models';
import { remembered } from '../live/remembered';
import { ConnectionStore } from '../stores/connection-store';
import { isLive, staleAccounts } from './stale-accounts';

/** Wie aktuell die Buchungen je Konto sind; Seiten mit eigenen Zahlen weisen darauf hin, wenn etwas veraltet ist. */
@Injectable({ providedIn: 'root' })
export class FreshnessStore {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);
  private readonly newer = signal<Record<string, number>>({});
  private readonly now = signal(Date.now());

  readonly ledger = remembered<AccountLedgerStatus[]>('ledger');
  readonly stale = computed(() => staleAccounts(this.ledger() ?? [], this.connections.all(), this.newer(), this.now()));

  constructor() {
    // Neue Buchungen sind da: Stand neu lesen, sofern ihn schon eine Seite braucht.
    let seen = this.connections.finished();
    effect(() => {
      const finished = this.connections.finished();
      if (finished === seen) return;
      seen = finished;
      untracked(() => { if (this.ledger()) this.load(); });
    });
    // Bank und Broker melden Bewegungen, die im Export noch fehlen; bei Wallets zeigt es der Vergleich mit der Blockchain.
    const asked = new Set<string>();
    effect(() => {
      for (const c of this.connections.all().filter((c) => !isLive(c) && !asked.has(c.accountId))) {
        const { accountId } = c;
        asked.add(accountId);
        const status: Observable<{ newerCount: number }> =
          c.provider === 'scalable' ? this.api.scalableStatus(accountId)
          : c.provider === 'wallet' ? this.api.walletStatus(accountId).pipe(map((s) => ({ newerCount: s.differences.length })))
          : this.api.bankStatus(accountId);
        status.subscribe({ next: (s) => this.newer.update((n) => ({ ...n, [accountId]: s.newerCount })), error: () => asked.delete(accountId) });
      }
    });
  }

  /** Der Hinweis ist eine Zugabe: Fällt die Abfrage aus, fehlt er nur. */
  load(): void {
    this.api.ledger().subscribe({ next: (l) => { this.now.set(Date.now()); this.ledger.set(l); }, error: () => undefined });
  }

  /** „Es gab nichts Neues“: Der Hinweis kommt für dieses Konto erst nach der nächsten Frist wieder. */
  confirm(accountId: string): void {
    this.api.confirmUpToDate(accountId).subscribe({ next: () => this.load(), error: () => undefined });
  }
}
