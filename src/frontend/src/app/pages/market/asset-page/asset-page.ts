import { Component, computed, inject, signal } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute } from '@angular/router';
import { LiveAsset, LiveAssets, MarketApi, MarketAsset, WorldId } from '../../../core/api/market-api';
import { poll } from '../../../core/live/poll';
import { chosenValue } from '../../../core/navigation/chosen-value';
import { PageView, currentView } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { NextDates } from '../next-dates/next-dates';
import { RiskTeaser } from '../../risk/risk-teaser/risk-teaser';
import { AssetDetail } from '../asset-detail/asset-detail';
import { AssetList } from '../asset-list/asset-list';
import { AssetMap } from '../asset-map/asset-map';
import { AssetStoryView } from '../asset-story/asset-story';
import { marketFeed } from '../market-feed';
import { MarketStatus } from '../market-status/market-status';
import { MarketTable } from '../market-table/market-table';
import { WorldDrivers } from '../world-drivers/world-drivers';
import { WorldGlance } from '../world-glance/world-glance';
import { DETAIL_VIEW, worldDef } from '../worlds';

/** So oft holt auch der Server höchstens neue Kurse. */
export const ASSETS_MS = 15_000;

const NEXT = {
  stocks: { path: '/markt/aktien/indikatoren', title: 'Indikatoren Aktien', about: 'Welche Signale schlagen an, und halfen sie früher?' },
  commodities: { path: '/markt/rohstoffe/indikatoren', title: 'Indikatoren Rohstoffe', about: 'Welche Signale schlagen an, und halfen sie früher?' },
};

const VIEWS: Record<'stocks' | 'commodities', PageView[]> = {
  stocks: [
    { id: 'ueberblick', label: 'Überblick', question: 'Wie stehen die Aktienmärkte, und was treibt sie?' },
    { id: DETAIL_VIEW, label: 'Ein Markt genau', question: 'Woher kam die Entwicklung, und was steckt dahinter?' },
    { id: 'vergleich', label: 'Vergleich', question: 'Welche Märkte sind stark, günstig oder gehen eigene Wege?' },
  ],
  commodities: [
    { id: 'ueberblick', label: 'Überblick', question: 'Wie stehen die Rohstoffe, und was treibt sie?' },
    { id: DETAIL_VIEW, label: 'Ein Rohstoff genau', question: 'Woher kam die Entwicklung, und wie voll sind die Lager?' },
    { id: 'vergleich', label: 'Vergleich', question: 'Welche Rohstoffe sind gerade stark?' },
  ],
};

/** Marktlage der Aktienmärkte oder Rohstoffe: Lage mit Treibern und Landkarte, ein Wert im Einzelnen und alle im Vergleich. */
@Component({
  selector: 'ks-asset-page',
  imports: [AssetDetail, AssetList, AssetMap, AssetStoryView, MarketStatus, MarketTable, MatFormFieldModule, MatSelectModule, NextDates, NextPage, RiskTeaser, ViewTabs, WorldDrivers, WorldGlance],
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
  protected readonly views = VIEWS[this.stocks ? 'stocks' : 'commodities'];
  protected readonly current = currentView(() => this.views);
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
  protected readonly groups = computed(() => {
    const w = this.world();
    const groups = new Map<string, MarketAsset[]>();
    for (const a of w?.assets ?? []) groups.set(a.group ?? '', [...(groups.get(a.group ?? '') ?? []), a]);
    return { whole: w?.index ?? null, parts: [...groups].map(([name, assets]) => ({ name, assets })) };
  });
  protected readonly ids = computed(() => this.world()?.assets.map((a) => a.id) ?? []);
  protected readonly inEuro = computed(() => this.selected()?.currency === 'EUR');

  constructor() {
    const api = inject(MarketApi);
    api.live().subscribe({ next: (q) => this.quotes.set(q), error: () => undefined });
    poll(ASSETS_MS, () => api.live(), (q) => this.quotes.set(q));
  }

  protected choose(id: string): void {
    this.value.choose(id);
  }

  protected refresh(): void {
    this.feed.refresh();
  }
}
