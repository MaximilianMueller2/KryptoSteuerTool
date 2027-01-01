import { Component, DOCUMENT, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { EMPTY, Subscription, expand, switchMap } from 'rxjs';
import { ForecastApi, ForecastCoin, ForecastView, ModelId } from '../../../core/api/forecast-api';
import { LastSeen } from '../../../core/live/remembered';
import { pauseOf } from '../../../core/live/visible';
import { lastValue, rememberValue } from '../../../core/navigation/chosen-value';
import { PageView, currentParts, currentView, grouped } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ValuePick } from '../../../core/navigation/value-pick/value-pick';
import { ViewPart } from '../../../core/navigation/view-part/view-part';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { AiForecast } from '../ai-forecast/ai-forecast';
import { coinBuy } from '../buy-zones/buy-model';
import { BuyZones } from '../buy-zones/buy-zones';
import { ChartOutlook } from '../chart-outlook/chart-outlook';
import { ClearSignals } from '../clear-signals/clear-signals';
import { CycleStages } from '../cycle-stages/cycle-stages';
import { ForecastGlance } from '../forecast-glance/forecast-glance';
import { GrindPhases } from '../grind-phases/grind-phases';
import { ForecastRecord } from '../forecast-record/forecast-record';
import { MODELS } from '../forecast-readings';
import { LevelChances } from '../level-chances/level-chances';
import { LiquidationTargets } from '../liquidation-targets/liquidation-targets';
import { NewsOutlook } from '../news-outlook/news-outlook';
import { PriceBoxes } from '../price-boxes/price-boxes';
import { PriceDrivers } from '../price-drivers/price-drivers';
import { CoinNotes } from '../coin-notes/coin-notes';
import { ForecastFactors } from '../forecast-factors/forecast-factors';
import { PriceOutlook } from '../price-outlook/price-outlook';
import { PriceRanges, rangesOf } from '../price-ranges/price-ranges';
import { WaveScenarios } from '../wave-scenarios/wave-scenarios';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** Abstand der Nachfragen, solange das Backend noch mit neuen Kursen rechnet. */
const FOLLOW_MS = 1_500;
/** Dauert es länger, seltener: Jede Antwort bringt die ganze Prognose mit. */
const MOST_MS = 10_000;

/** Prognose: Szenarien nach Elliott, Hoch und Tief des Zyklus, Kursspannen, Boden- und Top-Zonen und Muster, jeweils mit der bisherigen Trefferquote; auf Wunsch prüft und korrigiert eine KI die Spannen. */
@Component({
  selector: 'ks-forecast-page',
  imports: [PageInfo, AiForecast, BuyZones, ChartOutlook, ClearSignals, CoinNotes, CycleStages, ForecastFactors, ForecastGlance, ForecastRecord, GrindPhases, LevelChances, LiquidationTargets, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressBarModule, NewsOutlook, NextPage, PriceBoxes, PriceDrivers, PriceOutlook, PriceRanges, RouterLink, ValuePick, ViewPart, ViewTabs, WaveScenarios],
  templateUrl: './forecast-page.html',
  styleUrl: './forecast-page.scss',
})
export class ForecastPage implements OnInit {
  private readonly forecast = inject(ForecastApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly seen = inject(LastSeen).values;
  private readonly document = inject(DOCUMENT);
  private request?: Subscription;

  protected readonly coins = signal<ForecastCoin[]>([{ symbol: 'BTC', name: 'Bitcoin' }]);
  protected readonly symbol = signal((this.route.snapshot.queryParamMap.get('coin') ?? lastValue('crypto') ?? 'BTC').toUpperCase());
  protected readonly choices = computed(() => this.coins().map((c) => ({ id: c.symbol, name: c.name, note: c.symbol })));
  protected readonly name = computed(() => this.coins().find((c) => c.symbol === this.symbol())?.name ?? this.symbol());

  protected readonly view = signal(this.known());
  protected readonly names = MODELS;
  protected readonly picked = signal<ModelId | null>(null);
  /** Eine frische Korrektur der KI steht vorn, danach die Rechnungen der App. */
  protected readonly models = computed(() => {
    const v = this.view();
    return v ? [...(v.ai?.model ? [v.ai.model] : []), ...v.outlook.models] : [];
  });
  /** Gewählte Rechnung; vorgegeben ist die erste. */
  protected readonly model = computed(() => this.models().find((m) => m.id === this.picked()) ?? this.models()[0]);
  protected readonly ranges = computed(() => rangesOf(this.model()));
  protected readonly buy = computed(() => (this.view()?.buy ? coinBuy(this.view()!) : null));
  /** Erst die Antwort auf einen Blick, dahinter ihre Teile; ohne Inhalt fehlt eine Ansicht. */
  protected readonly views = computed<PageView[]>(() => {
    const [v, bitcoin] = [this.view(), this.symbol() === 'BTC'];
    return [
      { id: 'ueberblick', label: 'Überblick' },
      ...grouped('Kursspannen', [
        { id: 'spannen', label: 'Wo könnte der Kurs wann stehen?' },
        { id: 'gruende', label: 'Einflüsse', question: 'Was schiebt den Kurs?' },
      ]),
      ...grouped('Zonen & Zyklus', [
        ...(v?.buy || bitcoin ? [{ id: 'kaufen', label: 'Günstige Zonen', question: 'Welche Kurse waren gemessen an der Geschichte selten so günstig?' }] : []),
        ...(v?.outlook.cycle || (!v && bitcoin) ? [{ id: 'zyklus', label: 'Zyklus', question: bitcoin ? 'Wo lägen Tief und Hoch nach dem Vierjahreszyklus?' : 'Wo lägen Tief und Hoch, und was, wenn Bitcoin korrigiert?' }] : []),
        { id: 'signale', label: 'Signale', question: 'Deutet etwas auf einen Boden oder ein Top?' },
      ]),
    ];
  });
  protected readonly current = currentView(() => this.views());
  protected readonly parts = currentParts(() => this.views());
  /** Die Analyse der KI steht über allen Ansichten und ist auf Wunsch aufgeklappt. */
  protected readonly aiOpen = signal(false);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((p) => p.has('ki') && this.toAi());
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
  }

  ngOnInit(): void {
    this.forecast.coins().subscribe({ next: (c) => this.coins.set(c), error: () => undefined });
    this.load();
  }

  private known(): ForecastView | null {
    return (this.seen.get(key(this.symbol())) as ForecastView | undefined) ?? null;
  }

  protected pick(symbol: string): void {
    this.symbol.set(symbol);
    rememberValue('crypto', symbol);
    this.view.set(this.known());
    this.load();
    void this.router.navigate([], { relativeTo: this.route, queryParams: { coin: symbol === 'BTC' ? null : symbol, ki: null }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  /** Die KI rechnet nur bei Bitcoin mit; dort sieht sie auch nach Ereignissen der anderen Coins. */
  protected toAi(): void {
    this.aiOpen.set(true);
    if (this.symbol() !== 'BTC') this.pick('BTC');
  }

  /** Nach einer neuen oder gelöschten Analyse; die Seite bleibt dabei stehen. */
  protected reload(): void {
    this.forecast.view(this.symbol()).subscribe({ next: (v) => v && this.show(v), error: () => undefined });
  }

  /** Zeigt sofort den letzten Stand; rechnet das Backend noch mit neuen Kursen, folgt das Ergebnis von selbst. */
  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.request?.unsubscribe();
    const symbol = this.symbol();
    this.request = this.forecast.view(symbol).pipe(expand((v, i) => (v?.refreshing ? pauseOf(this.document, Math.min(MOST_MS, FOLLOW_MS * 1.3 ** i)).pipe(switchMap(() => this.forecast.view(symbol))) : EMPTY))).subscribe({
      next: (v) => {
        if (v) this.show(v);
        if (!v?.refreshing) this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  private show(v: ForecastView): void {
    this.seen.set(key(v.coin.symbol), v);
    // Eine verspätete Antwort zum vorigen Coin wird nur gemerkt.
    if (v.coin.symbol === this.symbol()) this.view.set(v);
  }
}

const key = (symbol: string) => `forecast-${symbol}`;
