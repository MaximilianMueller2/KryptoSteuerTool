import { Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute } from '@angular/router';
import { LiveAssets, MarketApi } from '../../../core/api/market-api';
import { BoardAsset } from '../../../core/api/indicator-api';
import { LIVE_MS, LivePrices, LivePricesApi } from '../../../core/live/live-prices';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { poll } from '../../../core/live/poll';
import type { ClassId } from '../../../core/navigation/areas';
import { VIEW_PARAM } from '../../../core/navigation/current-view';
import { chosenValue } from '../../../core/navigation/chosen-value';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { formatEur, formatMonth } from '../../../core/charts/scales';
import { BitcoinPage } from '../../bitcoin/bitcoin-page/bitcoin-page';
import { ASSETS_MS } from '../../market/asset-page/asset-page';
import { priceText, signedPercent } from '../../market/worlds';
import { IndicatorStore } from '../indicator-store';
import { ValueIndicators } from '../value-indicators/value-indicators';

interface Def { title: string; intro: string; pick: string; first: string; next: { path: string; title: string; about: string } }

const DEFS: Record<ClassId, Def> = {
  crypto: { title: 'Indikatoren Krypto', intro: 'Ist ein Coin gerade teuer oder günstig? Die bekannten Indikatoren und ob sie früher halfen.', pick: 'Coin', first: 'btc', next: { path: '/markt/krypto/prognose', title: 'Kursprognose Krypto', about: 'Wohin der Kurs mit welcher Chance laufen könnte' } },
  stocks: { title: 'Indikatoren Aktien', intro: 'Welche bekannten Signale schlagen gerade an, und halfen sie früher?', pick: 'Aktienmarkt', first: 'world', next: { path: '/markt/aktien/prognose', title: 'Kursprognose Aktien', about: 'Wo der Markt mit welcher Chance stehen könnte' } },
  commodities: { title: 'Indikatoren Rohstoffe', intro: 'Welche bekannten Signale schlagen gerade an, und halfen sie früher?', pick: 'Rohstoff', first: 'gold', next: { path: '/markt/rohstoffe/prognose', title: 'Kursprognose Rohstoffe', about: 'Wo der Preis mit welcher Chance stehen könnte' } },
};

/** Ansichten, die es nur für Bitcoin gibt. */
const BITCOIN_VIEWS = ['zyklus', 'stimmung', 'muster', 'hebel'];

/** Indikatoren einer Anlageklasse für den gewählten Wert. Bitcoin hat zusätzlich eigene Ansichten. */
@Component({
  selector: 'ks-indicator-page',
  imports: [BitcoinPage, LiveBadge, MatFormFieldModule, MatSelectModule, NextPage, ValueIndicators],
  templateUrl: './indicator-page.html',
  styleUrl: './indicator-page.scss',
})
export class IndicatorPage {
  protected readonly kind = inject(ActivatedRoute).snapshot.data['class'] as ClassId;
  protected readonly def = DEFS[this.kind];
  private readonly store = inject(IndicatorStore);
  private readonly value = chosenValue(this.kind);
  private readonly params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });
  /** Ein Verweis auf eine Ansicht, die es nur für Bitcoin gibt, meint Bitcoin, auch wenn zuletzt ein anderer Coin gewählt war. */
  private readonly onlyBitcoin = computed(() => this.kind === 'crypto' && !this.params().get('coin') && BITCOIN_VIEWS.includes(this.params().get(VIEW_PARAM) ?? ''));
  protected readonly board = computed(() => this.store.board(this.kind));
  protected readonly id = computed(() => {
    if (this.onlyBitcoin()) return 'btc';
    const [wanted, board] = [(this.value.id() ?? this.def.first).toLowerCase(), this.board()];
    // Ein gemerkter Wert, den es hier nicht gibt, soll keine leere Seite zeigen.
    return !board || board.assets.some((a) => a.id === wanted) ? wanted : this.def.first;
  });
  protected readonly bitcoin = computed(() => this.kind === 'crypto' && this.id() === 'btc');
  protected readonly asset = computed(() => this.board()?.assets.find((a) => a.id === this.id()) ?? null);
  protected readonly name = computed(() => this.asset()?.name ?? '');
  protected readonly groups = computed(() => {
    const groups = new Map<string, BoardAsset[]>();
    for (const a of this.board()?.assets ?? []) groups.set(a.group, [...(groups.get(a.group) ?? []), a]);
    return [...groups].map(([name, assets]) => ({ name, assets }));
  });

  private readonly coins = signal<LivePrices>({ atUtc: null, eurPrices: {} });
  private readonly quotes = signal<LiveAssets>({ atUtc: null, assets: [] });
  /** Laufender Kurs, wo es einen gibt; die Indikatoren selbst rechnen mit Schlusskursen. */
  protected readonly live = computed(() => {
    if (this.kind === 'crypto') {
      const price = this.coins().eurPrices[this.id().toUpperCase()];
      return price ? { price: formatEur(price), day: null, atUtc: this.coins().atUtc, fresh: 20_000 } : null;
    }
    const q = this.quotes().assets.find((a) => a.id === this.id());
    return q ? { price: q.price && q.unit ? priceText(q.price, q.unit) : null, day: signedPercent(q.change24h), atUtc: q.atUtc, fresh: 60_000 } : null;
  });
  protected readonly stand = computed(() => {
    const a = this.asset();
    return a ? (a.monthly ? `Berechnet mit Monatsmitteln bis ${formatMonth(a.day)}` : `Berechnet mit Schlusskursen bis ${a.day.split('-').reverse().join('.')}`) : '';
  });

  constructor() {
    effect(() => {
      if (this.onlyBitcoin()) this.value.choose('BTC');
    });
    this.store.load(this.kind);
    if (this.kind === 'crypto') {
      const api = inject(LivePricesApi);
      const ask = () => (this.bitcoin() ? null : api.get([this.id().toUpperCase()]));
      effect(() => void ask()?.subscribe({ next: (p) => this.coins.set(p), error: () => undefined }));
      poll(LIVE_MS, ask, (p) => this.coins.set(p));
    } else {
      const api = inject(MarketApi);
      api.live().subscribe({ next: (q) => this.quotes.set(q), error: () => undefined });
      poll(ASSETS_MS, () => api.live(), (q) => this.quotes.set(q));
    }
  }

  protected choose(id: string): void {
    this.value.choose(this.kind === 'crypto' ? id.toUpperCase() : id);
  }
}
