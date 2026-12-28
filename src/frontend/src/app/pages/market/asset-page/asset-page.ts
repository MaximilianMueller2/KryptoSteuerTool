import { Component, DOCUMENT, computed, effect, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { LiveAsset, LiveAssets, MarketApi, WorldId } from '../../../core/api/market-api';
import { poll } from '../../../core/live/poll';
import { chosenValue } from '../../../core/navigation/chosen-value';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { RiskTeaser } from '../../risk/risk-teaser/risk-teaser';
import { AssetDetail } from '../asset-detail/asset-detail';
import { AssetList } from '../asset-list/asset-list';
import { AssetMap } from '../asset-map/asset-map';
import { marketFeed } from '../market-feed';
import { MarketStatus } from '../market-status/market-status';
import { SignalList } from '../signal-list/signal-list';
import { WorldGlance } from '../world-glance/world-glance';
import { worldDef } from '../worlds';

/** So oft holt auch der Server höchstens neue Kurse. */
export const ASSETS_MS = 15_000;

const NEXT = {
  stocks: { path: '/markt/aktien/indikatoren', title: 'Indikatoren Aktien', about: 'Welche Signale schlagen an, und halfen sie früher?' },
  commodities: { path: '/markt/rohstoffe/indikatoren', title: 'Indikatoren Rohstoffe', about: 'Welche Signale schlagen an, und halfen sie früher?' },
};

/** Marktlage der Aktienmärkte oder Rohstoffe: Lage, Landkarte aller Werte, Verlauf des gewählten und was darauf wirkt. */
@Component({
  selector: 'ks-asset-page',
  imports: [AssetDetail, AssetList, AssetMap, MarketStatus, NextPage, RiskTeaser, SignalList, WorldGlance],
  templateUrl: './asset-page.html',
  styleUrl: './asset-page.scss',
})
export class AssetPage {
  private readonly feed = marketFeed();
  private readonly route = inject(ActivatedRoute);
  private readonly quotes = signal<LiveAssets>({ atUtc: null, assets: [] });
  protected readonly id = this.route.snapshot.data['world'] as WorldId;
  protected readonly stocks = this.id === 'stocks';
  private readonly value = chosenValue(this.stocks ? 'stocks' : 'commodities');
  protected readonly def = worldDef(this.id);
  protected readonly next = NEXT[this.stocks ? 'stocks' : 'commodities'];
  protected readonly view = this.feed.view;
  protected readonly failed = this.feed.failed;

  protected readonly world = computed(() => this.view()?.worlds.find((w) => w.id === this.id) ?? null);
  protected readonly live = computed<ReadonlyMap<string, LiveAsset>>(() => new Map(this.quotes().assets.map((a) => [a.id, a])));
  /** Gewählter Wert laut Adresse, sonst der zuletzt gewählte; ohne Wahl der ganze Markt. */
  protected readonly selected = computed(() => {
    const [w, id] = [this.world(), this.value.id()];
    return w ? (w.assets.find((a) => a.id === id) ?? w.index ?? w.assets[0] ?? null) : null;
  });
  protected readonly inEuro = computed(() => this.selected()?.currency === 'EUR');

  constructor() {
    const api = inject(MarketApi);
    // Der gewählte Verlauf rückt ins Bild, falls er darunter liegt; beim Öffnen der Seite bleibt alles, wo es ist.
    const document = inject(DOCUMENT);
    let shown: string | undefined;
    effect(() => {
      const id = this.selected()?.id;
      if (shown && id && id !== shown) document.getElementById('wert')?.scrollIntoView?.({ behavior: 'smooth', block: 'nearest' });
      shown = id ?? shown;
    });
    api.live().subscribe({ next: (q) => this.quotes.set(q), error: () => undefined });
    poll(ASSETS_MS, () => api.live(), (q) => this.quotes.set(q));
  }

  protected refresh(): void {
    this.feed.refresh();
  }
}
