import { Component, DOCUMENT, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, Subscription } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { Holding } from '../../../core/api/models';
import { CashFlowView, CashHint, PossessionValue, WealthApi, WealthHistoryView, WealthPosition, WealthView } from '../../../core/api/wealth-api';
import { StaleNotice } from '../../../core/freshness/stale-notice/stale-notice';
import { titleOf } from '../../../core/navigation/areas';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { nextLink, subPage } from '../../../core/navigation/sub-page';
import { followUp } from '../../../core/live/follow-up';
import { LIVE_MS, LivePrices, LivePricesApi } from '../../../core/live/live-prices';
import { poll } from '../../../core/live/poll';
import { remembered } from '../../../core/live/remembered';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { CashFlow } from '../cash-flow/cash-flow';
import { DepotLens } from '../depot-lens/depot-lens';
import { HoldingsTable } from '../holdings-table/holdings-table';
import { OpenFutures } from '../open-futures/open-futures';
import { PossessionForm } from '../possession-form/possession-form';
import { WealthEquivalent } from '../wealth-equivalent/wealth-equivalent';
import { WealthGroup } from '../wealth-group/wealth-group';
import { WealthHistory } from '../wealth-history/wealth-history';
import { WealthPlaces } from '../wealth-places/wealth-places';
import { WealthPie } from '../wealth-pie/wealth-pie';
import { WealthSummary } from '../wealth-summary/wealth-summary';
import { coinsOf, dayIn, dayWatch, pricesOf, withLive } from '../wealth-classes';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** So oft lädt die geöffnete Seite von selbst nach. Neue Kontostände angebundener Börsen erscheinen sofort, die Kurse laufen dazwischen weiter. */
const REFRESH_MS = 120_000;

/** Offenes Formular: neuer Eintrag (mit Vorgaben) oder ein bestehender. */
interface Editing { id: string | null; value: Partial<PossessionValue> }

/** Cockpit: alle Besitztümer mit aktuellem Wert, Aufteilung und Verlauf. */
@Component({
  selector: 'ks-wealth-page',
  imports: [PageInfo, Alert, RouterLink, CashFlow, DepotLens, HoldingsTable, MatButtonModule, MatIconModule, MatProgressBarModule, NextPage, OpenFutures, PossessionForm, StaleNotice, WealthEquivalent, WealthGroup, WealthHistory, WealthPie, WealthPlaces, WealthSummary],
  templateUrl: './wealth-page.html',
  styleUrl: './wealth-page.scss',
})
export class WealthPage {
  private readonly api = inject(WealthApi);
  private readonly ksApi = inject(KsApi);
  private readonly document = inject(DOCUMENT);
  private readonly connections = inject(ConnectionStore);

  private readonly stored = remembered<WealthView>('wealth');
  private historyRequest?: Subscription;
  private viewRequest?: Subscription;
  private holdingsRequest?: Subscription;
  private flowRequest?: Subscription;
  private readonly live = signal<LivePrices | null>(null);
  protected readonly view = computed(() => (this.stored() ? withLive(this.stored()!, this.live()) : null));
  /** Bestand mit Haltefristen; die Menge nennt die Börse, wo es geht. */
  protected readonly holdings = remembered<Holding[]>('holdings');
  protected readonly prices = computed(() => (this.view() ? pricesOf(this.view()!, this.live()) : null));
  protected readonly history = remembered<WealthHistoryView>('wealth-history');
  /** Fehlt er, fehlt nur dieser Abschnitt; der Rest der Seite braucht ihn nicht. */
  protected readonly flow = remembered<CashFlowView>('cash-flow');
  protected readonly historyState = signal<'loading' | 'ready' | 'failed'>(this.history() ? 'ready' : 'loading');
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Störungen beim Nachladen; anders als Fehler beim Speichern verschwinden sie, sobald es wieder klappt. */
  private readonly viewError = signal<string | null>(null);
  private readonly holdingsError = signal<string | null>(null);
  protected readonly problem = computed(() => this.error() ?? this.viewError() ?? this.holdingsError());
  protected closeProblem(): void {
    for (const e of [this.error, this.viewError, this.holdingsError]) e.set(null);
  }

  protected readonly editing = signal<Editing | null>(null);
  protected readonly today = computed(() => dayIn(this.view()?.atUtc ?? Date.now()));
  protected readonly empty = computed(() => this.view()?.groups.length === 0);

  /** Wert der Wertpapiere laut letztem Abruf, `null` ohne; ändert er sich, rechnet der Blick durch die Fonds neu. */
  protected readonly securities = computed(() => this.stored()?.groups.find((g) => g.class === 'Securities')?.valueEur ?? null);

  protected readonly tab = subPage('wealth').tab;
  protected readonly title = computed(() => titleOf(this.tab()));
  protected readonly next = computed(() => nextLink(this.tab()));

  private readonly takeView = followUp<WealthView>((v) => !!v.refreshing, () => this.api.view(), (v) => this.stored.set(v));
  /** Mit fehlenden Kursen zeigte die Linie falsche Einbrüche; bis dahin steht der vorige Verlauf oder der Ladebalken da. */
  private readonly takeHistory = followUp<WealthHistoryView | null>((h) => !!h?.refreshing, () => this.api.history(), (h) => {
    this.history.set(h);
    this.historyState.set('ready');
  }, false);

  private readonly takeFlow = followUp<CashFlowView | null>((f) => !!f?.refreshing, () => this.api.cashFlow(), (f) => this.flow.set(f));

  constructor() {
    const livePrices = inject(LivePricesApi);
    // „Von Hand eintragen“ auf der Startseite (`?neu=ja`): Formular öffnen, beim Neuladen aber nicht noch einmal.
    if (inject(ActivatedRoute).snapshot.queryParamMap.has('neu')) {
      this.editing.set({ id: null, value: {} });
      void inject(Router).navigate([], { queryParams: { neu: null }, queryParamsHandling: 'merge', replaceUrl: true });
    }
    this.reload();
    poll(LIVE_MS, () => (this.stored() ? livePrices.get([...new Set([...coinsOf(this.stored()!), ...(this.holdings() ?? []).map((h) => h.asset)])]) : null), (p) => this.live.set(p));
    poll(REFRESH_MS, () => (this.load(), null), () => undefined);
    inject(DestroyRef).onDestroy(() => {
      this.historyRequest?.unsubscribe();
      this.viewRequest?.unsubscribe();
      this.holdingsRequest?.unsubscribe();
      this.flowRequest?.unsubscribe();
    });
    // Der automatische Abruf ist fertig: neue Buchungen berücksichtigen.
    let seen = this.connections.finished();
    effect(() => {
      const finished = this.connections.finished();
      if (finished === seen) return;
      seen = finished;
      untracked(() => this.reload());
    });
    const newDay = dayWatch();
    effect(() => {
      if (newDay(this.history(), this.view())) untracked(() => this.loadHistory());
    });
    let at = this.connections.balancesAt();
    effect(() => {
      const next = this.connections.balancesAt();
      if (next === at) return;
      at = next;
      untracked(() => (this.load(), this.loadHoldings()));
    });
  }

  private reload(): void {
    this.load();
    this.loadHistory();
    this.flowRequest?.unsubscribe();
    this.flowRequest = this.api.cashFlow().subscribe({ next: this.takeFlow, error: () => undefined });
    this.loadHoldings();
  }

  private loadHoldings(): void {
    this.holdingsRequest?.unsubscribe();
    this.holdingsRequest = this.ksApi.holdings().subscribe({
      next: (h) => {
        this.holdings.set(h);
        this.holdingsError.set(null);
      },
      error: (e: unknown) => this.holdingsError.set(errorMessage(e)),
    });
  }

  /** Getrennt vom Rest, weil frühere Kurse beim ersten Mal eine Weile brauchen. */
  protected loadHistory(): void {
    if (!this.history()) this.historyState.set('loading');
    this.historyRequest?.unsubscribe();
    this.historyRequest = this.api.history().subscribe({
      next: this.takeHistory,
      error: () => this.historyState.set('failed'),
    });
  }

  /** Eine laufende Anfrage könnte noch den Stand vor einer Änderung bringen, deshalb ersetzt die neue sie. */
  protected load(): void {
    this.viewRequest?.unsubscribe();
    this.loading.set(true);
    this.viewRequest = this.api.view().subscribe({
      next: (v) => {
        this.viewError.set(null);
        this.takeView(v);
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.viewError.set(errorMessage(e));
        this.loading.set(false);
      },
    });
  }

  protected add(hint?: CashHint): void {
    this.editing.set({ id: null, value: hint ? { name: `Guthaben bei ${hint.account}`, class: 'Cash', accountId: hint.accountId } : {} });
    this.document.defaultView?.scrollTo({ top: 0, behavior: 'smooth' });
  }

  protected edit(p: WealthPosition): void {
    this.editing.set({ id: p.possessionId, value: { name: p.name, class: p.class, valueEur: p.valueEur ?? undefined, accountId: p.accountId, metal: p.metal ?? undefined, loan: p.loan ?? undefined } });
    this.document.defaultView?.scrollTo({ top: 0, behavior: 'smooth' });
  }

  protected save(value: PossessionValue): void {
    this.run(this.api.save(value, this.editing()?.id ?? null), () => this.editing.set(null));
  }

  /** Derselbe Wert gilt ab heute. */
  protected confirmValue(p: WealthPosition): void {
    this.run(this.api.save({ name: p.name, class: p.class, valueEur: p.valueEur!, valuedOn: null, accountId: p.accountId }, p.possessionId));
  }

  protected remove(p: WealthPosition): void {
    if (confirm(`„${p.name}“ aus dem Vermögen entfernen? Der bisherige Verlauf bleibt.`)) this.run(this.api.remove(p.possessionId!));
  }

  protected saveQuote(q: { assetId: string; eurPrice: number }): void {
    this.run(this.api.saveQuote(q.assetId, q.eurPrice));
  }

  private run(action: Observable<unknown>, done?: () => void): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        this.busy.set(false);
        done?.();
        this.reload();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
