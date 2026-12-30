import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { namePage } from '../../../core/navigation/crumbs/page-name';
import { CoinCard, CoinProfile, CoinSheet, CoinsApi } from '../../../core/api/coins-api';
import { ForecastApi } from '../../../core/api/forecast-api';
import { formatDay } from '../../../core/charts/scales';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { followUp } from '../../../core/live/follow-up';
import { LIVE_MS, LivePrices, LivePricesApi } from '../../../core/live/live-prices';
import { poll } from '../../../core/live/poll';
import { PageView, currentView } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { CoinNumbers } from '../coin-numbers/coin-numbers';
import { GROUPS, percentText, priceText } from '../coin-readings';
import { CoinStrengths } from '../coin-strengths/coin-strengths';

/** Steckbrief eines Coins: erst auf einen Blick, dann was dahintersteckt und wie es weitergehen könnte. */
@Component({
  selector: 'ks-coin-page',
  imports: [CoinNumbers, CoinStrengths, LiveBadge, MatButtonModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, NextPage, ProviderLogo, RouterLink, ViewTabs],
  templateUrl: './coin-page.html',
  styleUrl: './coin-page.scss',
})
export class CoinPage {
  private readonly api = inject(CoinsApi);
  private readonly prices = inject(LivePricesApi);

  protected readonly symbol = signal('');
  protected readonly sheet = signal<CoinSheet | null>(null);
  protected readonly state = signal<'loading' | 'ready' | 'missing' | 'failed'>('loading');
  protected readonly cards = signal<CoinCard[]>([]);
  private readonly forecasts = signal<string[]>([]);
  private readonly live = signal<LivePrices | null>(null);

  protected readonly name = computed(() => this.sheet()?.profile?.name ?? this.sheet()?.brief?.name ?? this.symbol());
  protected readonly group = computed(() => GROUPS.find((g) => g.id === this.sheet()?.profile?.group)?.label);
  protected readonly since = computed(() => this.sheet()?.profile?.since ?? this.sheet()?.brief?.since ?? null);
  protected readonly price = computed(() => {
    const [s, l] = [this.sheet(), this.live()];
    const now = s && l?.eurPrices[s.symbol];
    return now ? { text: priceText(now), at: l!.atUtc } : s?.facts ? { text: priceText(s.facts.priceEur), at: s.facts.atUtc } : null;
  });
  protected readonly change = computed(() => {
    const c = this.sheet()?.facts?.change24h ?? null;
    return c === null ? null : { text: percentText(c), up: c >= 0 };
  });
  protected readonly canForecast = computed(() => this.forecasts().includes(this.sheet()?.symbol ?? ''));

  protected readonly views = computed<PageView[]>(() => [
    { id: 'ueberblick', label: 'Auf einen Blick', question: `Wie stark ist ${this.name()}, und wo hakt es?` },
    { id: 'dahinter', label: 'Was steckt dahinter?', question: 'Was der Coin kann, wer ihn baut und wozu das gut ist.' },
    { id: 'zukunft', label: 'Heute und morgen', question: 'Wie weit das Projekt ist, wohin es gehen könnte und woran es scheitern könnte.' },
  ]);
  protected readonly current = currentView(() => this.views());
  protected readonly answers = computed(() => {
    const p = this.sheet()?.profile;
    if (!p) return [];
    return this.current() === 'dahinter'
      ? [
          { icon: 'build', title: `Was kann ${p.name}?`, text: p.what },
          { icon: 'groups', title: 'Wer steckt dahinter?', text: p.who },
          { icon: 'flag', title: 'Was ist die Vision?', text: p.vision },
          { icon: 'public', title: 'Wie macht er die Welt besser?', text: p.world },
        ]
      : [
          { icon: 'today', title: 'Wie etabliert ist er heute?', text: p.now },
          { icon: 'trending_up', title: 'Wie könnte es weitergehen?', text: p.next },
          { icon: 'construction', title: 'Was müsste besser werden?', text: p.improve },
          { icon: 'warning', title: 'Woran könnte er scheitern?', list: p.risks },
        ];
  });

  protected readonly otherSymbol = signal<string | null>(null);
  protected readonly other = signal<CoinProfile | null>(null);
  protected readonly choices = computed(() => this.cards().filter((c) => c.symbol !== this.sheet()?.symbol).sort((a, b) => a.name.localeCompare(b.name)));
  protected readonly day = formatDay;

  private readonly take = followUp<CoinSheet>((s) => s.symbol === this.sheet()?.symbol && !s.facts, () => this.api.get(this.sheet()!.symbol), (s) => this.sheet()?.symbol === s.symbol && this.sheet.set(s));

  constructor() {
    namePage(() => this.sheet() ? this.name() : null);
    this.api.list().subscribe({ next: (c) => this.cards.set(c), error: () => undefined });
    inject(ForecastApi).coins().subscribe({ next: (c) => this.forecasts.set(c.map((x) => x.symbol)), error: () => undefined });
    poll(LIVE_MS, () => (this.sheet() ? this.prices.get([this.sheet()!.symbol]) : null), (l) => this.live.set(l));
    inject(ActivatedRoute).paramMap.pipe(
      map((p) => p.get('symbol')?.toUpperCase() ?? ''),
      switchMap((symbol) => {
        this.symbol.set(symbol);
        this.sheet.set(null);
        this.live.set(null);
        this.compare(null);
        this.state.set('loading');
        return this.api.get(symbol).pipe(catchError((e: HttpErrorResponse) => of(e.status === 404 ? 'missing' as const : 'failed' as const)));
      }),
      takeUntilDestroyed(),
    ).subscribe((r) => {
      if (typeof r === 'string') return this.state.set(r);
      this.sheet.set(r);
      this.take(r);
      this.state.set('ready');
    });
  }

  protected compare(symbol: string | null): void {
    this.otherSymbol.set(symbol);
    this.other.set(null);
    if (symbol) this.api.get(symbol).subscribe({ next: (s) => this.otherSymbol() === symbol && this.other.set(s.profile), error: () => this.otherSymbol.set(null) });
  }
}
