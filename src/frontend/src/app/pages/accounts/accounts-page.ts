import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi, errorMessage } from '../../core/api/ks-api';
import { Account, AccountBalance, AccountLedgerStatus, AccountStats, Balances, Holding } from '../../core/api/models';
import { LIVE_MS, LivePrices, LivePricesApi } from '../../core/live/live-prices';
import { poll } from '../../core/live/poll';
import { remembered } from '../../core/live/remembered';
import { ConnectionStore } from '../../core/stores/connection-store';
import { OverviewStore } from '../../core/stores/overview-store';
import { FreshnessStore } from '../../core/freshness/freshness-store';
import { StaleNotice } from '../../core/freshness/stale-notice/stale-notice';
import { FolderWatch } from '../../core/upload/folder-watch/folder-watch';
import { UploadService } from '../../core/upload/upload-service';
import { AccountCard } from './account-card/account-card';
import { AccountForm, AccountFormValue } from './account-form/account-form';
import { BatchImport } from '../../core/upload/batch-import/batch-import';
import { HoldingsTable } from './holdings-table/holdings-table';
import { withLive } from './live-balance/live-values';

/** Konten: Exporte hochladen, Konten mit allen Angaben fürs Finanzamt pflegen und den heutigen Bestand sehen. */
@Component({
  selector: 'ks-accounts-page',
  imports: [RouterLink, MatButtonModule, MatIconModule, AccountCard, AccountForm, BatchImport, FolderWatch, HoldingsTable, StaleNotice],
  templateUrl: './accounts-page.html',
  styleUrl: './accounts-page.scss',
})
export class AccountsPage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  private readonly connections = inject(ConnectionStore);
  protected readonly upload = inject(UploadService);

  private readonly known = remembered<Account[]>('accounts');
  protected readonly accounts = computed(() => this.known() ?? []);
  private readonly knownHoldings = remembered<Holding[]>('holdings');
  protected readonly holdings = computed(() => this.knownHoldings() ?? []);
  /** Lädt der Hinweis auf veraltete Daten, der hier immer dabei ist. */
  private readonly freshness = inject(FreshnessStore);
  private readonly stored = remembered<Balances>('balances');
  private readonly live = signal<LivePrices | null>(null);
  private readonly balances = computed(() => (this.stored() ? withLive(this.stored()!, this.live()) : null));
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Anbieter aus der Adresse (`?anbieter=`), z. B. vom Finder; das Formular ist dann schon ausgefüllt. */
  protected preset = inject(ActivatedRoute).snapshot.queryParamMap.get('anbieter');
  private readonly router = inject(Router);
  protected readonly adding = signal(!!this.preset);

  protected readonly prices = computed(() => (this.balances()?.pricesAtUtc ? this.balances()!.eurPrices : null));
  /** Ohne Buchungen steht das große Feld auf der Seite; nach dem ersten Upload bleibt es, sonst verschwände das Ergebnis. */
  protected readonly first = signal(false);
  protected readonly none = computed(() => this.store.overview()?.transactions === 0);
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
      untracked(() => { this.load(); this.store.refresh(); });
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
    return this.freshness.ledger()?.find((l) => l.accountId === id);
  }

  protected balanceOf(id: string): AccountBalance | undefined {
    return this.balances()?.accounts.find((b) => b.accountId === id);
  }

  private load(): void {
    const error = (e: unknown) => this.error.set(errorMessage(e));
    this.api.listAccounts().subscribe({ next: (a) => this.known.set(a), error });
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
    this.freshness.load();
    this.store.refresh();
  }

  protected closeForm(): void {
    this.adding.set(false);
    if (!this.preset) return;
    this.preset = null;
    void this.router.navigate([], { queryParams: { anbieter: null }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  protected create(v: AccountFormValue): void {
    this.busy.set(true);
    this.error.set(null);
    this.api
      .createAccount({ name: v.name, type: v.type, platform: v.platform, country: v.country || null, subAccount: v.subAccount || null, identifier: v.identifier || null })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.closeForm();
          this.reload();
        },
        error: (e: unknown) => {
          this.busy.set(false);
          this.error.set(errorMessage(e));
        },
      });
  }
}
