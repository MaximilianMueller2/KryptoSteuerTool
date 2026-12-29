import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { CoinAspect, CoinCard, CoinsApi } from '../../../core/api/coins-api';
import { WealthApi, WealthView } from '../../../core/api/wealth-api';
import { formatNumber } from '../../../core/charts/scales';
import { followUp } from '../../../core/live/follow-up';
import { LivePricesApi } from '../../../core/live/live-prices';
import { remembered } from '../../../core/live/remembered';
import { poll } from '../../../core/live/poll';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { CoinFilter, CoinShow } from '../coin-filter';
import { ASPECTS, GROUPS, ageOf, holdings, match, percentText, priceText } from '../coin-readings';
import { ScoreCell } from '../score-cell/score-cell';

/** In der Liste genügt ein ruhiger Takt. */
const PRICES_MS = 10_000;
/** So viele Coins stehen ohne Auswahl zuerst da; der Rest kommt auf Knopfdruck. */
const FIRST = 15;

/** Alle Coins mit Steckbrief im Vergleich: filtern, nach eigenen Wünschen sortieren und unter die Lupe nehmen. */
@Component({
  selector: 'ks-coins-page',
  imports: [MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatSelectModule, NextPage, ProviderLogo, RouterLink, ScoreCell],
  templateUrl: './coins-page.html',
  styleUrl: './coins-page.scss',
})
export class CoinsPage implements OnInit {
  private readonly api = inject(CoinsApi);
  private readonly wealthApi = inject(WealthApi);
  private readonly prices = inject(LivePricesApi);
  protected readonly filter = inject(CoinFilter);

  protected readonly aspects = ASPECTS;
  protected readonly groups = GROUPS;
  protected readonly cards = remembered<CoinCard[]>('coins');
  protected readonly failed = signal(false);
  private readonly wealth = remembered<WealthView>('wealth');
  private readonly live = signal<Record<string, number>>({});

  private readonly held = computed(() => (this.wealth() ? holdings(this.wealth()!, this.cards() ?? []) : new Map<string, number | null>()));
  protected readonly shows = computed<{ id: CoinShow; label: string }[]>(() => [
    { id: 'all', label: 'Alle' },
    ...(this.held().size ? [{ id: 'held' as const, label: `In deinem Bestand (${this.held().size})` }] : []),
    { id: 'old', label: 'Urgesteine bis 2017' },
    { id: 'new', label: 'Newcomer ab 2023' },
  ]);

  protected readonly rows = computed(() => {
    const [show, group, wanted, query] = [this.filter.show(), this.filter.group(), this.filter.wanted(), this.filter.search().trim().toLowerCase()];
    const held = this.held();
    const has = (...texts: string[]) => texts.some((t) => t.toLowerCase().includes(query));
    const rows = (this.cards() ?? [])
      .filter((c) => (show === 'all' || (show === 'held' ? held.has(c.symbol) : ageOf(c.since) === show)) && (!group || c.group === group) && (!query || has(c.symbol, c.name, ...c.aliases)))
      .map((c) => {
        const price = this.live()[c.symbol] ?? c.facts?.priceEur;
        const change = c.facts?.change24h ?? null;
        return {
          symbol: c.symbol, name: c.name, summary: c.summary, scores: c.scores as CoinCard['scores'] | null, group: GROUPS.find((g) => g.id === c.group)!.label, held: held.has(c.symbol),
          price: price === undefined ? null : priceText(price), change: change === null ? null : { text: percentText(change), up: change >= 0 },
          match: match(c, wanted), rank: c.facts?.rank ?? Infinity, value: held.get(c.symbol) ?? 0,
        };
      });
    if (show === 'held' && !group)
      for (const [symbol, value] of held)
        if (!this.cards()!.some((c) => c.symbol === symbol) && (!query || has(symbol)))
          rows.push({ symbol, name: symbol, summary: 'Noch kein Steckbrief. Du siehst die Kurzbeschreibung von CoinGecko.', scores: null, group: '', held: true, price: null, change: null, match: wanted.length ? 0 : null, rank: Infinity, value: value ?? 0 });
    return rows.sort((a, b) => (b.match ?? 0) - (a.match ?? 0) || (show === 'held' ? b.value - a.value : 0) || (a.rank === b.rank ? 0 : a.rank - b.rank) || a.name.localeCompare(b.name));
  });
  /** Ohne Zahlen von CoinGecko fehlt die Größe. */
  protected readonly unranked = computed(() => (this.cards() ?? []).length > 0 && this.cards()!.every((c) => !c.facts));
  protected readonly all = signal(false);
  /** Ohne eigene Auswahl nur die größten; wer filtert oder sucht, bekommt alle Treffer. */
  protected readonly visible = computed(() => {
    const chosen = this.filter.show() !== 'all' || this.filter.group() || this.filter.search().trim();
    return this.all() || chosen ? this.rows() : this.rows().slice(0, FIRST);
  });
  protected readonly lookup = computed(() => {
    const s = this.filter.search().trim().toUpperCase();
    return /^[A-Z0-9]{1,20}$/.test(s) ? s : null;
  });
  protected readonly score = (v: number): string => formatNumber(v, 1);
  protected readonly wants = (id: CoinAspect): boolean => this.filter.wanted().includes(id);

  private readonly take = followUp<CoinCard[]>((c) => c.length > 0 && c.every((x) => !x.facts), () => this.api.list(), (c) => this.cards.set(c));

  constructor() {
    poll(PRICES_MS, () => this.prices.get((this.cards() ?? []).map((c) => c.symbol)), (l) => this.live.set(l.eurPrices));
  }

  ngOnInit(): void {
    this.load();
    // Ohne Cockpit fehlt nur der Filter für den eigenen Bestand.
    this.wealthApi.view().subscribe({ next: (v) => this.wealth.set(v), error: () => this.filter.show.update((s) => (s === 'held' ? 'all' : s)) });
  }

  protected load(): void {
    this.failed.set(false);
    this.api.list().subscribe({ next: this.take, error: () => this.failed.set(true) });
  }

  protected toggle(id: CoinAspect): void {
    this.filter.wanted.update((w) => (w.includes(id) ? w.filter((x) => x !== id) : [...w, id]));
  }

  protected reset(): void {
    this.filter.show.set('all');
    this.filter.group.set(null);
    this.filter.search.set('');
  }
}
