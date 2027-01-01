import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { CoinAspect, CoinCard, CoinsApi } from '../../../core/api/coins-api';
import { ChoicePicker } from '../../../core/choice/choice';
import { formatNumber } from '../../../core/charts/scales';
import { followUp } from '../../../core/live/follow-up';
import { LivePricesApi } from '../../../core/live/live-prices';
import { remembered } from '../../../core/live/remembered';
import { poll } from '../../../core/live/poll';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { CoinFilter, CoinShow } from '../coin-filter';
import { ASPECTS, GROUPS, ageOf, match, percentText, priceText } from '../coin-readings';
import { ScoreCell } from '../score-cell/score-cell';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** In der Liste genügt ein ruhiger Takt. */
const PRICES_MS = 10_000;
/** So viele Coins stehen ohne Auswahl zuerst da; der Rest kommt auf Knopfdruck. */
const FIRST = 15;

/** Alle Coins mit Steckbrief im Vergleich: filtern, nach Merkmalen sortieren und unter die Lupe nehmen. Für alle gleich: Vom Bestand des Nutzers weiß die Seite nichts. */
@Component({
  selector: 'ks-coins-page',
  imports: [ChoicePicker, PageInfo, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatSelectModule, NextPage, ProviderLogo, RouterLink, ScoreCell],
  templateUrl: './coins-page.html',
  styleUrl: './coins-page.scss',
})
export class CoinsPage implements OnInit {
  private readonly api = inject(CoinsApi);
  private readonly prices = inject(LivePricesApi);
  protected readonly filter = inject(CoinFilter);

  protected readonly aspects = ASPECTS;
  protected readonly wishes = ASPECTS.map((a) => ({ id: a.id, label: a.label, title: a.question }));
  protected readonly groups = GROUPS;
  protected readonly cards = remembered<CoinCard[]>('coins');
  protected readonly failed = signal(false);
  private readonly live = signal<Record<string, number>>({});

  protected readonly shows: { id: CoinShow; label: string }[] = [{ id: 'all', label: 'Alle' }, { id: 'old', label: 'Urgesteine bis 2017' }, { id: 'new', label: 'Newcomer ab 2023' }];

  protected readonly rows = computed(() => {
    const [show, group, wanted, query] = [this.filter.show(), this.filter.group(), this.filter.wanted(), this.filter.search().trim().toLowerCase()];
    const has = (...texts: string[]) => texts.some((t) => t.toLowerCase().includes(query));
    const rows = (this.cards() ?? [])
      .filter((c) => (show === 'all' || ageOf(c.since) === show) && (!group || c.group === group) && (!query || has(c.symbol, c.name, ...c.aliases)))
      .map((c) => {
        const price = this.live()[c.symbol] ?? c.facts?.priceEur;
        const change = c.facts?.change24h ?? null;
        return {
          symbol: c.symbol, name: c.name, summary: c.summary, scores: c.scores, group: GROUPS.find((g) => g.id === c.group)!.label,
          price: price === undefined ? null : priceText(price), change: change === null ? null : { text: percentText(change), up: change >= 0 },
          match: match(c, wanted), rank: c.facts?.rank ?? Infinity,
        };
      });
    return rows.sort((a, b) => (b.match ?? 0) - (a.match ?? 0) || (a.rank === b.rank ? 0 : a.rank - b.rank) || a.name.localeCompare(b.name));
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
