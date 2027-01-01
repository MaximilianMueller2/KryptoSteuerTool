import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { Observable, Subscription, finalize } from 'rxjs';
import { KsApi } from '../../../core/api/ks-api';
import { FinanceApi, HintsView } from '../../../core/api/finance-api';
import { MarketApi, WorldsView } from '../../../core/api/market-api';
import { Balances, FilingListItem, Holding, ProfileOverview } from '../../../core/api/models';
import { WealthApi, WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { FreshnessStore } from '../../../core/freshness/freshness-store';
import { PageInfo } from '../../../core/navigation/page-info/page-info';
import { followUp } from '../../../core/live/follow-up';
import { LIVE_MS, LivePrices, LivePricesApi } from '../../../core/live/live-prices';
import { poll } from '../../../core/live/poll';
import { remembered } from '../../../core/live/remembered';
import { MENU_AREAS, linkOf } from '../../../core/navigation/areas';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { OverviewStore } from '../../../core/stores/overview-store';
import { BatchImport } from '../../../core/upload/batch-import/batch-import';
import { taxSteps } from '../../tax-overview/tax-steps';
import { coinsOf, dayWatch, withLive } from '../../wealth/wealth-classes';
import { AccountsTile } from '../accounts-tile/accounts-tile';
import { FinanceTile } from '../finance-tile/finance-tile';
import { MarketTile } from '../market-tile/market-tile';
import { NewsTile } from '../news-tile/news-tile';
import { TaxFreeTile } from '../tax-free-tile/tax-free-tile';
import { TaxTile } from '../tax-tile/tax-tile';
import { Todo } from '../todo/todo';
import { todoItems } from '../todo/todo-items';
import { WealthTile } from '../wealth-tile/wealth-tile';

/** Solange im Hintergrund Marktdaten laden, fragt die Seite so oft nach. */
const WORLDS_MS = 5_000;
/** So lange wartet der erste Aufbau auf alle Kacheln. */
const PATIENCE_MS = 1_000;

/** So viele Zeilen brauchen Finanzplan und Offenes zusammen, um neben dem Vermögen die Höhe zu füllen. */
const BESIDE_ROWS = 4;

/** Startseite: das Wichtigste aus allen Bereichen auf einen Blick. Jede Kachel führt zu ihren Einzelheiten; ohne Daten steht hier der Einstieg. */
@Component({
  selector: 'ks-start-page',
  imports: [PageInfo, MatIconModule, RouterLink, AccountsTile, BatchImport, FinanceTile, MarketTile, NewsTile, TaxFreeTile, TaxTile, Todo, WealthTile],
  templateUrl: './start-page.html',
  styleUrl: './start-page.scss',
})
export class StartPage {
  private readonly api = inject(KsApi);
  private readonly wealthApi = inject(WealthApi);
  private readonly finance = inject(FinanceApi);
  private readonly market = inject(MarketApi);
  private readonly connections = inject(ConnectionStore);
  private readonly freshness = inject(FreshnessStore);
  private asked = new Subscription();
  private askedHistory: Subscription | undefined;
  protected readonly store = inject(OverviewStore);

  protected readonly filings = remembered<FilingListItem[]>('filings');
  private readonly profiles = remembered<ProfileOverview>('tax-profiles');
  private readonly storedWealth = remembered<WealthView>('wealth');
  protected readonly history = remembered<WealthHistoryView>('wealth-history');
  protected readonly holdings = remembered<Holding[]>('holdings');
  private readonly balances = remembered<Balances>('balances');
  protected readonly hints = remembered<HintsView>('finance-hints');
  protected readonly worlds = remembered<WorldsView>('worlds');
  private readonly live = signal<LivePrices | null>(null);

  protected readonly wealth = computed(() => (this.storedWealth()?.groups.length ? withLive(this.storedWealth()!, this.live()) : null));
  /** Kurse aus den Kontoständen, mit den laufenden überschrieben. */
  protected readonly prices = computed(() => {
    const [stored, live] = [this.balances(), this.live()];
    return stored?.pricesAtUtc || live?.atUtc ? { ...stored?.eurPrices, ...(live?.atUtc ? live.eurPrices : {}) } : null;
  });

  /** Abgegeben wird meist für das letzte abgeschlossene Jahr. */
  protected readonly year = new Date().getFullYear() - 1;
  protected readonly steps = computed(() => {
    const [overview, filings, profiles] = [this.store.overview(), this.filings(), this.profiles()];
    return overview && filings && profiles ? taxSteps(this.year, overview, filings, profiles) : null;
  });
  /** Offenes aus allen Bereichen; ohne Buchungen steht der Einstieg da. */
  protected readonly todo = computed(() => (this.fresh() || !this.store.overview() ? null : todoItems({ year: this.year, steps: this.steps(), holdings: this.holdings() ?? [], stale: this.freshness.stale(), hints: this.planned() })));
  /** Finanzplan und Offenes stehen nur neben dem Vermögen, wenn sie zusammen etwa so hoch sind; sonst bliebe dort ein Loch. Dann stehen sie nebeneinander darunter. */
  protected readonly flat = computed(() => {
    const plan = this.planned();
    return !this.wealth() || (plan?.saving ? 1 : 0) + (plan?.last ? 1 : 0) + (this.todo()?.length ?? 0) < BESIDE_ROWS;
  });
  /** Beim ersten Öffnen erscheinen die Kacheln zusammen, sonst schöbe jede neue die anderen weg. Fehlt nach einer Sekunde noch etwas, geht es ohne weiter. */
  protected readonly ready = signal(this.storedWealth() !== null);
  private readonly open = signal(0);

  /** Noch keine Buchungen: Statt leerer Kacheln steht der Einstieg da, solange dort gerade hochgeladen wird auch danach noch. */
  protected readonly uploaded = signal(false);
  protected readonly fresh = computed(() => this.store.overview()?.transactions === 0 || this.uploaded());

  /** Ohne Buchungen und ohne Bank steht der Einstieg da, keine Kachel. */
  protected readonly planned = computed(() => (this.hints() && (this.hints()!.bank || this.store.overview()?.transactions) ? this.hints() : null));

  /** Wer neu ist, sieht, was aus den Konten entsteht. */
  protected readonly areas = MENU_AREAS.filter((a) => a.group === 'own').map((a) => ({ id: a.id, label: a.label, icon: a.icon, purpose: a.purpose, link: linkOf(a.tabs[0]) }));

  private readonly takeWealth = followUp<WealthView>((w) => !!w.refreshing, () => this.wealthApi.view(), (w) => this.storedWealth.set(w));
  private readonly takeHints = followUp<HintsView>((h) => h.refreshing, () => this.finance.hints(), (h) => this.hints.set(h));
  private readonly takeHistory = followUp<WealthHistoryView | null>((h) => !!h?.refreshing, () => this.wealthApi.history(), (h) => this.history.set(h), false);

  constructor() {
    const livePrices = inject(LivePricesApi);
    this.freshness.load();
    this.load();
    this.loadWorlds();
    const patience = setTimeout(() => this.ready.set(true), PATIENCE_MS);
    inject(DestroyRef).onDestroy(() => clearTimeout(patience));
    // Einmal sichtbar, bleiben sie es, auch wenn später neu geladen wird.
    effect(() => {
      if (this.open() === 0 && this.store.overview()) this.ready.set(true);
    });
    poll(WORLDS_MS, () => (this.worlds()?.refreshing ? this.market.worlds() : null), (w) => this.worlds.set(w));
    poll(LIVE_MS, () => livePrices.get([...(this.storedWealth() ? coinsOf(this.storedWealth()!) : []), ...(this.holdings() ?? []).map((h) => h.asset)]), (p) => this.live.set(p));
    const newDay = dayWatch();
    effect(() => {
      if (newDay(this.history(), this.wealth())) untracked(() => this.loadHistory());
    });
    // Neue Buchungen oder Kontostände: alle Zahlen neu laden.
    let seen = `${this.connections.finished()}|${this.connections.balancesAt()}`;
    effect(() => {
      const next = `${this.connections.finished()}|${this.connections.balancesAt()}`;
      if (next === seen) return;
      seen = next;
      untracked(() => this.load());
    });
  }

  protected arrived(): void {
    this.uploaded.set(true);
    this.connections.arrived();
  }

  /** Jede Kachel erscheint, sobald ihre Zahlen da sind; fällt eine Abfrage aus, bleibt der letzte Stand. */
  private load(): void {
    const error = () => undefined;
    // Eine überholte Antwort käme sonst womöglich nach der neueren an und bliebe stehen.
    this.asked.unsubscribe();
    this.asked = new Subscription();
    this.store.refresh();
    this.asked.add(this.counted(this.api.filings()).subscribe({ next: (f) => this.filings.set(f), error }));
    this.asked.add(this.counted(this.api.taxProfiles()).subscribe({ next: (p) => this.profiles.set(p), error }));
    this.asked.add(this.counted(this.api.holdings()).subscribe({ next: (h) => this.holdings.set(h), error }));
    this.asked.add(this.api.balances().subscribe({ next: (b) => this.balances.set(b), error }));
    this.asked.add(this.counted(this.wealthApi.view()).subscribe({ next: this.takeWealth, error }));
    this.asked.add(this.counted(this.finance.hints()).subscribe({ next: this.takeHints, error }));
    this.loadHistory();
  }

  private counted<T>(request: Observable<T>): Observable<T> {
    this.open.update((n) => n + 1);
    return request.pipe(finalize(() => this.open.update((n) => n - 1)));
  }

  private loadHistory(): void {
    this.askedHistory?.unsubscribe();
    this.askedHistory = this.counted(this.wealthApi.history()).subscribe({ next: this.takeHistory, error: () => undefined });
  }

  private loadWorlds(): void {
    this.counted(this.market.worlds()).subscribe({ next: (w) => this.worlds.set(w), error: () => undefined });
  }
}
