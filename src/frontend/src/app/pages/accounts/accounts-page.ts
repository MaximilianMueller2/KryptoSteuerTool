import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi, errorMessage } from '../../core/api/ks-api';
import { Account, AccountBalance, AccountLedgerStatus, AccountStats, Balances, Holding } from '../../core/api/models';
import { LIVE_MS, LivePrices, LivePricesApi } from '../../core/live/live-prices';
import { poll } from '../../core/live/poll';
import { remembered } from '../../core/live/remembered';
import { ConnectionStore } from '../../core/stores/connection-store';
import { OverviewStore } from '../../core/stores/overview-store';
import { AccountCard } from './account-card/account-card';
import { AccountForm, AccountFormValue } from './account-form/account-form';
import { BatchImport } from './batch-import/batch-import';
import { HoldingsTable } from './holdings-table/holdings-table';
import { withLive } from './live-balance/live-values';

/** Konten: Exporte hochladen, Konten mit allen Angaben fürs Finanzamt pflegen und den heutigen Bestand sehen. */
@Component({
  selector: 'ks-accounts-page',
  imports: [RouterLink, MatButtonModule, MatIconModule, AccountCard, AccountForm, BatchImport, HoldingsTable],
  templateUrl: './accounts-page.html',
  styleUrl: './accounts-page.scss',
})
export class AccountsPage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  private readonly connections = inject(ConnectionStore);

  private readonly known = remembered<Account[]>('accounts');
  protected readonly accounts = computed(() => this.known() ?? []);
  private readonly knownHoldings = remembered<Holding[]>('holdings');
  protected readonly holdings = computed(() => this.knownHoldings() ?? []);
  private readonly ledger = remembered<AccountLedgerStatus[]>('ledger');
  private readonly stored = remembered<Balances>('balances');
  private readonly live = signal<LivePrices | null>(null);
  private readonly balances = computed(() => (this.stored() ? withLive(this.stored()!, this.live()) : null));
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly adding = signal(false);

  protected readonly prices = computed(() => (this.balances()?.pricesAtUtc ? this.balances()!.eurPrices : null));
  protected readonly hasData = computed(() => (this.store.overview()?.transactions ?? 0) > 0);

  constructor() {
    const livePrices = inject(LivePricesApi);
    this.load();
    poll(LIVE_MS, () => (this.stored() ? livePrices.get([...this.holdings().map((h) => h.asset), ...this.stored()!.accounts.flatMap((a) => a.items.map((i) => i.asset))]) : null), (p) => this.live.set(p));
    // Der automatische Abruf ist fertig: neue Buchungen und Kontostände anzeigen.
    let seen = this.connections.finished();
    effect(() => {
      const finished = this.connections.finished();
      if (finished === seen) return;
      seen = finished;
      untracked(() => this.reload());
    });
    let at = this.connections.balancesAt();
    effect(() => {
      const next = this.connections.balancesAt();
      if (next === at) return;
      at = next;
      untracked(() => this.loadBalances());
    });
  }

  protected statsOf(id: string): AccountStats | undefined {
    return this.store.overview()?.accountStats.find((s) => s.id === id);
  }

  protected ledgerOf(id: string): AccountLedgerStatus | undefined {
    return this.ledger()?.find((l) => l.accountId === id);
  }

  protected balanceOf(id: string): AccountBalance | undefined {
    return this.balances()?.accounts.find((b) => b.accountId === id);
  }

  private load(): void {
    const error = (e: unknown) => this.error.set(errorMessage(e));
    this.api.listAccounts().subscribe({ next: (a) => this.known.set(a), error });
    this.api.ledger().subscribe({ next: (l) => this.ledger.set(l), error });
    this.api.holdings().subscribe({ next: (h) => this.knownHoldings.set(h), error });
    this.loadBalances();
  }

  /** Kontostände sind eine Zugabe: Fällt die Abfrage aus, bleibt die Seite ohne Fehlermeldung benutzbar. */
  private loadBalances(): void {
    this.api.balances().subscribe({ next: (b) => this.stored.set(b), error: () => undefined });
  }

  /** Nach Änderungen Konten, Datenbestand, Bestand und Übersicht (Kennzahlen, Navigation) neu laden. */
  protected reload(): void {
    this.load();
    this.store.refresh();
  }

  protected create(v: AccountFormValue): void {
    this.busy.set(true);
    this.error.set(null);
    this.api
      .createAccount({ name: v.name, type: v.type, platform: v.platform, country: v.country || null, subAccount: v.subAccount || null, identifier: v.identifier || null })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.adding.set(false);
          this.reload();
        },
        error: (e: unknown) => {
          this.busy.set(false);
          this.error.set(errorMessage(e));
        },
      });
  }
}
