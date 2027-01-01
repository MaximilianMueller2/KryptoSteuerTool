import { Component, computed, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { WorldId } from '../../../core/api/market-api';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { AssetList } from '../asset-list/asset-list';
import { MarketChart } from '../market-chart/market-chart';
import { marketFeed } from '../market-feed';
import { MarketStatus } from '../market-status/market-status';
import { SignalList } from '../signal-list/signal-list';
import { WorldGlance } from '../world-glance/world-glance';
import { WorldSwitch } from '../world-switch/world-switch';
import { chartOf, contextOf, worldDef } from '../worlds';
import { ChartStyle } from '../../../core/charts/chart-style/chart-style';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** Nach den Altcoins geht es mit der nächsten Seite von Krypto weiter. */
const AFTER_LAST = { path: '/markt/krypto/indikatoren', title: 'Indikatoren Krypto', about: 'Ist ein Coin gerade teuer oder günstig?' };

/** OG-Coins oder Altcoins: Lage auf einen Blick, was darin steckt, was darauf wirkt und der Verlauf. */
@Component({
  selector: 'ks-world-page',
  imports: [PageInfo, ChartStyle, AssetList, MarketChart, MarketStatus, NextPage, SignalList, WorldGlance, WorldSwitch],
  templateUrl: './world-page.html',
  styleUrl: './world-page.scss',
})
export class WorldPage {
  private readonly feed = marketFeed();
  protected readonly id = inject(ActivatedRoute).snapshot.data['world'] as WorldId;
  protected readonly def = worldDef(this.id);
  protected readonly view = this.feed.view;
  protected readonly failed = this.feed.failed;

  protected readonly world = computed(() => this.view()?.worlds.find((w) => w.id === this.id) ?? null);
  protected readonly context = computed(() => (this.view() ? contextOf(this.id, this.view()!) : []));
  protected readonly chart = computed(() => (this.view() && this.world() ? chartOf(this.world()!, this.view()!) : null));
  protected readonly next = computed(() => {
    const def = this.id === 'og' ? worldDef('alts') : null;
    return def ? { path: def.path, title: def.title, about: def.what } : AFTER_LAST;
  });

  protected refresh(): void {
    this.feed.refresh();
  }
}
