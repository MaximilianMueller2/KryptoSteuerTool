import { Component, computed, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute } from '@angular/router';
import { WorldId } from '../../../core/api/market-api';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { AssetList } from '../asset-list/asset-list';
import { MarketChart } from '../market-chart/market-chart';
import { MarketDial } from '../market-dial/market-dial';
import { marketFeed } from '../market-feed';
import { drivers } from '../market-readings';
import { MarketStatus } from '../market-status/market-status';
import { SignalList } from '../signal-list/signal-list';
import { WorldSwitch } from '../world-switch/world-switch';
import { WORLDS, chartOf, contextOf, gaps, headline, signedPercent, worldDef } from '../worlds';

const AFTER_LAST = { path: '/markt/indikatoren', title: 'Bitcoin-Indikatoren', about: 'Ist Bitcoin gerade teuer oder günstig?' };

/** Ein Markt neben Bitcoin: Lage auf einen Blick, was darin steckt, was darauf wirkt und der Verlauf. */
@Component({
  selector: 'ks-world-page',
  imports: [AssetList, MarketChart, MarketDial, MarketStatus, MatIconModule, NextPage, SignalList, WorldSwitch],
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
  protected readonly headline = computed(() => (this.world() ? headline(this.world()!) : ''));
  protected readonly gaps = computed(() => (this.world() && !this.view()!.refreshing ? gaps(this.world()!).join(', ') : ''));
  protected readonly drivers = computed(() => drivers(this.world()?.signals ?? []));
  protected readonly context = computed(() => (this.view() ? contextOf(this.id, this.view()!) : []));
  protected readonly chart = computed(() => (this.view() && this.world() ? chartOf(this.world()!, this.view()!) : null));
  protected readonly changes = computed(() => {
    const a = this.world()?.index;
    return a ? [['30 Tage', a.month], ['90 Tage', a.quarter], ['1 Jahr', a.year]].map(([name, v]) => ({ name: name as string, value: signedPercent(v as number | null) ?? '–', css: v === null ? '' : (v as number) >= 0 ? 'up' : 'down' })) : [];
  });
  protected readonly next = computed(() => {
    const def = WORLDS[WORLDS.findIndex((w) => w.id === this.id) + 1];
    return def ? { path: def.path, title: def.title, about: def.what } : AFTER_LAST;
  });

  protected refresh(): void {
    this.feed.refresh();
  }
}
