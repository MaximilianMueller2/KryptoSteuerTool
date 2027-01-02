import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable, catchError, distinctUntilChanged, filter, map, of, startWith, switchMap, tap } from 'rxjs';
import { LiveAssets, MarketApi } from '../../../core/api/market-api';
import { AssetOutlookView, OutlookApi, OutlookBoard } from '../../../core/api/outlook-api';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { poll } from '../../../core/live/poll';
import { LastSeen, remembered } from '../../../core/live/remembered';
import type { ClassId } from '../../../core/navigation/areas';
import { chosenValue } from '../../../core/navigation/chosen-value';
import { PageView, currentParts, currentView, grouped } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ValuePick } from '../../../core/navigation/value-pick/value-pick';
import { ViewPart } from '../../../core/navigation/view-part/view-part';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { ASSETS_MS } from '../../market/asset-page/asset-page';
import { AiForecast } from '../../market/ai-forecast/ai-forecast';
import { BuyZones } from '../../market/buy-zones/buy-zones';
import { ChartOutlook } from '../../market/chart-outlook/chart-outlook';
import { GlanceTiles } from '../../market/glance-tiles/glance-tiles';
import { PriceRanges } from '../../market/price-ranges/price-ranges';
import { ounceNote, priceText, signedPercent } from '../../market/worlds';
import { OutlookChart } from '../outlook-chart/outlook-chart';
import { OutlookCompare } from '../outlook-compare/outlook-compare';
import { OutlookFactors } from '../outlook-factors/outlook-factors';
import { OutlookMoves } from '../outlook-moves/outlook-moves';
import { OutlookRecord } from '../outlook-record/outlook-record';
import { FUND_GAP, amountsOf, buyOf, canAsk, hiddenReading, isShown, originOf, rangesOf, tilesOf, withAi } from '../outlook-readings';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

interface Def { title: string; pick: string; first: string; next: { path: string; title: string; about: string } }
const DEFS: Record<'stocks' | 'commodities', Def> = {
  stocks: { title: 'Kursprognose Aktien', pick: 'Aktienmarkt', first: 'world', next: { path: '/markt/rohstoffe/prognose', title: 'Kursprognose Rohstoffe', about: 'Dieselbe Rechnung für Gold, Öl und Co.' } },
  commodities: { title: 'Kursprognose Rohstoffe', pick: 'Rohstoff', first: 'gold', next: { path: '/markt', title: 'Alle Märkte', about: 'Wie stehen Krypto, Aktien und Rohstoffe gerade?' } },
};
interface Loaded { view: AssetOutlookView | null; failed: boolean }

/** Neue Schlusskurse kommen einmal am Tag, beim ersten Start fehlende Werte nach und nach. */
const REFRESH_MS = 60_000;

/** Kursprognose eines Aktienmarkts oder Rohstoffs: Spannen, günstige Zonen und wie gut dieselbe Rechnung früher traf. */
@Component({
  selector: 'ks-outlook-page',
  imports: [PageInfo, AiForecast, BuyZones, ChartOutlook, GlanceTiles, LiveBadge, MatButtonModule, MatButtonToggleModule, MatIconModule, NextPage, OutlookChart, OutlookCompare, OutlookFactors, OutlookMoves, OutlookRecord, PriceRanges, RouterLink, ValuePick, ViewPart, ViewTabs],
  templateUrl: './outlook-page.html',
  styleUrl: './outlook-page.scss',
})
export class OutlookPage {
  private readonly route = inject(ActivatedRoute);
  protected readonly kind = this.route.snapshot.data['class'] as 'stocks' | 'commodities';
  protected readonly def = DEFS[this.kind];
  private readonly api = inject(OutlookApi);
  private readonly seen = inject(LastSeen).values;
  private readonly value = chosenValue(this.kind as ClassId);
  private readonly tries = signal(0);
  protected readonly board = remembered<OutlookBoard>(`outlook/${this.kind}`);
  protected readonly boardFailed = signal(false);

  protected readonly id = computed(() => {
    const [wanted, board] = [(this.value.id() ?? this.def.first).toLowerCase(), this.board()];
    // Ein gemerkter Wert, den es hier nicht gibt, soll keine leere Seite zeigen.
    return !board || board.assets.some((a) => a.id === wanted) ? wanted : this.def.first;
  });
  protected readonly asset = computed(() => this.board()?.assets.find((a) => a.id === this.id()) ?? null);

  /** Der Tag gehört zum Schlüssel, damit ein neuer Kurs die Prognose neu lädt. Vor der Übersicht steht nicht fest, ob es den Wert gibt. */
  private readonly loaded = toSignal(toObservable(computed(() => (this.board() ? `${this.id()}/${this.asset()?.day ?? ''}/${this.tries()}` : ''))).pipe(filter(Boolean), distinctUntilChanged(), switchMap((key) => this.fetch(key.split('/')[0]))), { initialValue: { view: null, failed: false } });
  protected readonly view = computed(() => this.loaded().view);
  protected readonly failed = computed(() => (this.loaded().failed || this.boardFailed()) && !this.view());

  protected readonly shown = computed(() => this.view()?.outlook.horizons.some(isShown) ?? false);
  protected readonly views = computed<PageView[]>(() => [
    { id: 'ueberblick', label: 'Überblick' },
    ...grouped('Kursspannen', [
      { id: 'spannen', label: 'Wo könnte der Kurs wann stehen?' },
      { id: 'chart', label: 'Chartanalyse', question: 'Wo liegen Unterstützung und Widerstand, und welche Muster laufen gerade?' },
      { id: 'gruende', label: 'Einflüsse', question: 'Was steckt in der Rechnung, und was half früher nicht?' },
      { id: 'bilanz', label: 'Trefferquote', question: 'Wie oft stimmte das früher?' },
    ]),
    { id: 'kaufen', label: 'Günstige Zonen', question: 'Welche Kurse waren gemessen an der Geschichte selten so günstig?' },
  ]);
  protected readonly current = currentView(() => this.views());
  protected readonly parts = currentParts(() => this.views());

  /** Der Kasten der KI steht über allen Ansichten, aber nur, wo sie etwas prüfen kann. */
  protected readonly ai = computed(() => { const v = this.view(); return v && canAsk(v) ? [{ kind: this.kind, id: v.id, name: v.name }] : []; });
  protected readonly aiOpen = signal(false);
  protected readonly corrected = computed(() => !!this.view()?.ai?.horizons?.length);
  protected readonly picked = signal<'app' | 'ai'>('ai');
  protected readonly withAi = computed(() => this.corrected() && this.picked() === 'ai');
  /** Was die Ansichten zeigen: mit frischer Korrektur der KI oder nur die Rechnung der App. Einflüsse und Trefferquote gelten immer für die App. */
  protected readonly used = computed(() => (this.withAi() ? withAi(this.view()!) : this.view()!));
  protected readonly tiles = computed(() => tilesOf(this.used()));
  protected readonly ranges = computed(() => rangesOf(this.used()));
  protected readonly amounts = computed(() => amountsOf(this.view()!));
  protected readonly hidden = computed(() => hiddenReading(this.view()!));
  protected readonly buy = computed(() => buyOf(this.view()!));
  protected readonly origin = computed(() => originOf(this.view()!));
  protected readonly fundGap = computed(() => FUND_GAP.includes(this.view()?.group ?? ''));

  private readonly quotes = signal<LiveAssets>({ atUtc: null, assets: [] });
  /** Laufender Kurs, wo es einen gibt; die Prognose selbst rechnet mit Schlusskursen. */
  protected readonly live = computed(() => {
    const q = this.quotes().assets.find((a) => a.id === this.id());
    return q ? { price: q.price && q.unit ? priceText(q.price, q.unit) : null, gram: ounceNote(q.price, q.unit), day: signedPercent(q.change24h), atUtc: q.atUtc } : null;
  });

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((p) => p.has('ki') && this.aiOpen.set(true));
    this.load();
    poll(REFRESH_MS, () => this.api.board(this.kind), (b) => this.board.set(b));
    const market = inject(MarketApi);
    market.live().subscribe({ next: (q) => this.quotes.set(q), error: () => undefined });
    poll(ASSETS_MS, () => market.live(), (q) => this.quotes.set(q));
  }

  protected choose(id: string): void {
    this.value.choose(id);
  }

  /** Nach einer neuen oder gelöschten Analyse; die Seite bleibt dabei stehen. */
  protected reload(): void {
    this.tries.update((n) => n + 1);
  }

  protected retry(): void {
    this.tries.update((n) => n + 1);
    this.load();
  }

  private load(): void {
    this.api.board(this.kind).subscribe({
      next: (b) => {
        this.board.set(b);
        this.boardFailed.set(false);
      },
      error: () => this.boardFailed.set(true),
    });
  }

  private fetch(id: string): Observable<Loaded> {
    const key = `outlook/${this.kind}/${id}`;
    const before: Loaded = { view: (this.seen.get(key) as AssetOutlookView | undefined) ?? null, failed: false };
    return this.api.view(this.kind, id).pipe(tap((v) => this.seen.set(key, v)), map((view): Loaded => ({ view, failed: false })), catchError(() => of<Loaded>({ ...before, failed: !before.view })), startWith(before));
  }
}
