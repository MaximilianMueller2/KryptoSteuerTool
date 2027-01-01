import { Component, DOCUMENT, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Alert } from '../../core/alert/alert';
import { KsApi, errorMessage } from '../../core/api/ks-api';
import { Subscription, map } from 'rxjs';
import { Account, AccountBalance, AccountLedgerStatus, AccountStats, AccountType, Balances, keepsBookings } from '../../core/api/models';
import { WealthApi, WealthView } from '../../core/api/wealth-api';
import { followUp } from '../../core/live/follow-up';
import { LIVE_MS, LivePrices, LivePricesApi } from '../../core/live/live-prices';
import { poll } from '../../core/live/poll';
import { remembered } from '../../core/live/remembered';
import { scrollToSection } from '../../core/navigation/scroll-to';
import { ConnectionStore } from '../../core/stores/connection-store';
import { OverviewStore } from '../../core/stores/overview-store';
import { FreshnessStore } from '../../core/freshness/freshness-store';
import { StaleNotice } from '../../core/freshness/stale-notice/stale-notice';
import { FolderWatch } from '../../core/upload/folder-watch/folder-watch';
import { UploadService } from '../../core/upload/upload-service';
import { AccountCard } from './account-card/account-card';
import { AccountForm, AccountFormValue } from './account-form/account-form';
import { BatchImport } from '../../core/upload/batch-import/batch-import';
import { coinsOf, withLive as wealthWithLive } from '../wealth/wealth-classes';
import { CATEGORY_OF, CategoryId, categoriesOf } from './account-categories';
import { CategoryCard } from './category-card/category-card';
import { withLive } from './live-balance/live-values';
import { PageInfo } from '../../core/navigation/page-info/page-info';

/** Konten: Exporte hochladen, Konten mit allen Angaben fürs Finanzamt pflegen und den heutigen Bestand sehen. */
@Component({
  selector: 'ks-accounts-page',
  imports: [PageInfo, Alert, RouterLink, MatButtonModule, MatIconModule, AccountCard, AccountForm, BatchImport, CategoryCard, FolderWatch, StaleNotice],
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
  /** Lädt der Hinweis auf veraltete Daten, der hier immer dabei ist. */
  private readonly freshness = inject(FreshnessStore);
  private readonly stored = remembered<Balances>('balances');
  private readonly live = signal<LivePrices | null>(null);
  private readonly balances = computed(() => (this.stored() ? withLive(this.stored()!, this.live()) : null));
  /** Werte je Kategorie; dieselben wie unter „Vermögen“. */
  private readonly wealth = remembered<WealthView>('wealth');
  private readonly wealthApi = inject(WealthApi);
  private readonly takeWealth = followUp<WealthView>((w) => !!w.refreshing, () => this.wealthApi.view(), (w) => this.wealth.set(w));
  private wealthRequest?: Subscription;
  protected readonly categories = computed(() => categoriesOf(this.accounts(), this.wealth() && wealthWithLive(this.wealth()!, this.live()), this.accounts().flatMap((a) => this.connections.of(a.id) ?? []), this.freshness.ledger() ?? []));
  /** Selbst auf- oder zugeklappt; bleibt beim Zurückkehren stehen. Vorgabe: Gibt es nur eine Kontoart, steht sie offen. */
  private readonly own = remembered<Partial<Record<CategoryId, boolean>>>('account-categories');
  private readonly single = computed(() => new Set(this.accounts().map((a) => a.type)).size === 1);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Störung beim Nachladen; sie verschwindet, sobald es wieder klappt. */
  protected readonly loadError = signal<string | null>(null);
  /** Anbieter aus der Adresse (`?anbieter=`), z. B. vom Finder; das Formular ist dann schon ausgefüllt. */
  protected preset = inject(ActivatedRoute).snapshot.queryParamMap.get('anbieter');
  /** `?art=bank`: Jemand will ein Bankkonto verbinden, z. B. vom Finanzplan aus; die Suche zeigt dann nur Banken. */
  protected only: AccountType | null = inject(ActivatedRoute).snapshot.queryParamMap.get('art') === 'bank' ? 'Bank' : null;
  private readonly router = inject(Router);
  protected readonly adding = signal(!!this.preset || !!this.only);
  /** `?neu=ja`: von anderen Seiten gleich zur Suche nach dem Anbieter. */
  private readonly asked = toSignal(inject(ActivatedRoute).queryParamMap.pipe(map((p) => p.has('neu'))));

  /** Ohne Buchungen steht das große Feld auf der Seite; nach dem ersten Upload bleibt es, sonst verschwände das Ergebnis. */
  protected readonly first = signal(false);
  protected readonly uploadable = computed(() => this.accounts().filter(keepsBookings));
  protected readonly none = computed(() => this.store.overview()?.transactions === 0);
  protected readonly hasData = computed(() => (this.store.overview()?.transactions ?? 0) > 0);

  constructor() {
    const livePrices = inject(LivePricesApi);
    effect(() => { if (this.asked()) untracked(() => this.adding.set(true)); });
    this.load();
    poll(LIVE_MS, () => {
      const coins = new Set([...(this.stored()?.accounts ?? []).flatMap((a) => a.items.map((i) => i.asset)), ...(this.wealth() ? coinsOf(this.wealth()!) : [])]);
      return coins.size ? livePrices.get([...coins]) : null;
    }, (p) => this.live.set(p));
    // Der automatische Abruf ist fertig: neue Buchungen und Kontostände anzeigen.
    let seen = this.connections.finished();
    effect(() => {
      const finished = this.connections.finished();
      if (finished === seen) return;
      seen = finished;
      untracked(() => { this.load(); this.store.refresh(); });
    });
    // „Zum Konto“ von anderen Seiten (`?konto=`): Kategorie aufklappen und hinspringen.
    let wanted = inject(ActivatedRoute).snapshot.queryParamMap.get('konto');
    const document = inject(DOCUMENT);
    effect(() => {
      const account = wanted ? this.accounts().find((a) => a.id === wanted) : undefined;
      if (!account) return;
      wanted = null;
      untracked(() => this.setOpen(CATEGORY_OF[account.type], true));
      scrollToSection(document, `konto-${account.id}`);
    });
    let at = this.connections.balancesAt();
    effect(() => {
      const next = this.connections.balancesAt();
      if (next === at) return;
      at = next;
      untracked(() => this.loadBalances());
    });
  }

  protected isOpen(id: CategoryId): boolean {
    return this.own()?.[id] ?? (this.single() && !!this.categories().find((c) => c.id === id)?.accounts.length);
  }

  protected setOpen(id: CategoryId, open: boolean): void {
    this.own.update((o) => ({ ...o, [id]: open }));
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
    this.api.listAccounts().subscribe({
      next: (a) => {
        this.known.set(a);
        this.loadError.set(null);
      },
      error: (e: unknown) => this.loadError.set(errorMessage(e)),
    });
    this.loadBalances();
  }

  /** Kontostände sind eine Zugabe: Fällt die Abfrage aus, bleibt die Seite ohne Fehlermeldung benutzbar. */
  private loadBalances(): void {
    this.api.balances().subscribe({ next: (b) => this.stored.set(b), error: () => undefined });
    this.wealthRequest?.unsubscribe();
    this.wealthRequest = this.wealthApi.view().subscribe({ next: this.takeWealth, error: () => undefined });
  }

  /** Nach Änderungen Konten, Datenbestand und Übersicht (Kennzahlen, Navigation) neu laden. */
  protected reload(): void {
    this.load();
    this.freshness.load();
    this.store.refresh();
  }

  protected closeForm(): void {
    this.adding.set(false);
    if (!this.preset && !this.only && !this.asked()) return;
    this.preset = this.only = null;
    void this.router.navigate([], { queryParams: { anbieter: null, art: null, neu: null }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  protected create(v: AccountFormValue): void {
    this.busy.set(true);
    this.error.set(null);
    this.api
      .createAccount({ name: v.name, type: v.type, platform: v.platform, country: v.country || null, subAccount: v.subAccount || null, identifier: v.identifier || null })
      .subscribe({
        next: () => {
          this.busy.set(false);
          // Das neue Konto soll zu sehen sein, dort steht der nächste Schritt.
          this.setOpen(CATEGORY_OF[v.type], true);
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
