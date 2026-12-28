import { NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { EMPTY, Subscription, expand, switchMap, timer } from 'rxjs';
import { ForecastApi, ForecastCoin, ForecastView, ModelId } from '../../../core/api/forecast-api';
import { AiApi } from '../../../core/api/ai-api';
import { LastSeen } from '../../../core/live/remembered';
import { lastValue, rememberValue } from '../../../core/navigation/chosen-value';
import { PageView, currentView } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ValuePick } from '../../../core/navigation/value-pick/value-pick';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { AiForecast } from '../ai-forecast/ai-forecast';
import { AiStatus } from '../ai-status/ai-status';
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

/** So oft fragt die Seite nach, solange die KI ihre Analyse von selbst erneuert. */
const RENEW_MS = 5_000;
/** Abstand der Nachfragen, solange das Backend noch mit neuen Kursen rechnet. */
const FOLLOW_MS = 1_500;

/** Prognose: Szenarien nach Elliott, Hoch und Tief des Zyklus, Kursspannen, Boden- und Top-Zonen und Muster, jeweils mit der bisherigen Trefferquote; auf Wunsch prüft und korrigiert eine KI die Spannen. */
@Component({
  selector: 'ks-forecast-page',
  imports: [AiForecast, AiStatus, BuyZones, ChartOutlook, ClearSignals, CoinNotes, CycleStages, ForecastFactors, ForecastGlance, ForecastRecord, GrindPhases, LevelChances, LiquidationTargets, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressBarModule, NewsOutlook, NextPage, NgTemplateOutlet, PriceBoxes, PriceDrivers, PriceOutlook, PriceRanges, RouterLink, ValuePick, ViewTabs, WaveScenarios],
  templateUrl: './forecast-page.html',
  styleUrl: './forecast-page.scss',
})
export class ForecastPage implements OnInit {
  private readonly forecast = inject(ForecastApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly ai = inject(AiApi);
  private readonly seen = inject(LastSeen).values;
  private request?: Subscription;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private asked = false;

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
      ...(v?.outlook.cycle || (!v && bitcoin) ? [{ id: 'zyklus', label: 'Zyklus', question: bitcoin ? 'Wann wären Kauf oder Verkauf nach dem Vierjahreszyklus günstig?' : 'Wann wären Kauf oder Verkauf günstig, und was, wenn Bitcoin korrigiert?' }] : []),
      { id: 'spannen', label: 'Kursspannen', question: 'Wo könnte der Kurs wann stehen, und wie oft stimmte das früher?' },
      { id: 'signale', label: 'Signale', question: 'Deutet etwas auf einen Boden oder ein Top?' },
      ...(v?.buy || bitcoin ? [{ id: 'kaufen', label: 'Kaufzonen', question: 'Welche Kurse waren gemessen an der Geschichte selten so günstig?' }] : []),
      { id: 'gruende', label: bitcoin ? 'Einflüsse & KI' : 'Einflüsse', question: bitcoin ? 'Was schiebt den Kurs, und was sagt eine KI dazu?' : 'Was schiebt den Kurs?' },
    ];
  });
  protected readonly current = currentView(() => this.views());
  /** Die KI erneuert ihre Analyse gerade von selbst. */
  protected readonly renewing = signal(false);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      this.request?.unsubscribe();
    });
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
    void this.router.navigate([], { relativeTo: this.route, queryParams: { coin: symbol === 'BTC' ? null : symbol }, replaceUrl: true });
  }

  /** Nach einer neuen oder gelöschten Analyse; die Seite bleibt dabei stehen. */
  protected reload(): void {
    this.forecast.view(this.symbol()).subscribe({ next: (v) => v && this.show(v), error: () => undefined });
  }

  /** Einmal je Besuch; ob eine Analyse erlaubt und fällig ist, entscheidet das Backend. */
  private renew(): void {
    if (this.asked || this.symbol() !== 'BTC') return;
    this.asked = true;
    this.ai.renew().subscribe({ next: ({ started }) => started && this.watch(), error: () => undefined });
  }

  private watch(): void {
    this.renewing.set(true);
    this.timer = setTimeout(() => this.ai.view().subscribe({
      next: ({ running }) => {
        if (running) return this.watch();
        this.renewing.set(false);
        this.reload();
      },
      error: () => this.watch(),
    }), RENEW_MS);
  }

  /** Zeigt sofort den letzten Stand; rechnet das Backend noch mit neuen Kursen, folgt das Ergebnis von selbst. */
  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.request?.unsubscribe();
    const symbol = this.symbol();
    this.request = this.forecast.view(symbol).pipe(expand((v) => (v?.refreshing ? timer(FOLLOW_MS).pipe(switchMap(() => this.forecast.view(symbol))) : EMPTY))).subscribe({
      next: (v) => {
        if (v) this.show(v);
        if (!v?.refreshing) this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
      complete: () => this.view() && this.renew(),
    });
  }

  private show(v: ForecastView): void {
    this.view.set(v);
    this.seen.set(key(v.coin.symbol), v);
  }
}

const key = (symbol: string) => `forecast-${symbol}`;
