import { Component, computed } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { PageView, currentView } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { MarketBars } from '../market-bars/market-bars';
import { marketFeed } from '../market-feed';
import { MarketStatus } from '../market-status/market-status';
import { NewsList } from '../news-list/news-list';
import { SocialFeed } from '../social-feed/social-feed';
import { WorldCard } from '../world-card/world-card';
import { balance } from '../worlds';

const VIEWS: PageView[] = [{ id: 'maerkte', label: 'Alle Märkte' }, { id: 'meldungen', label: 'Meldungen', question: 'Was ist gerade passiert? Beiträge und Schlagzeilen gehen nicht in die Lage ein.' }];

/** Einstieg in den Markt: Bitcoin, OG-Coins, Altcoins, Aktien und Rohstoffe nebeneinander, dazu die Meldungen. */
@Component({
  selector: 'ks-market-overview',
  imports: [MarketBars, MarketStatus, MatIconModule, NewsList, NextPage, SocialFeed, ViewTabs, WorldCard],
  templateUrl: './market-overview.html',
  styleUrl: './market-overview.scss',
})
export class MarketOverview {
  private readonly feed = marketFeed();
  protected readonly view = this.feed.view;
  protected readonly failed = this.feed.failed;
  protected readonly views = VIEWS;
  protected readonly current = currentView(() => VIEWS);
  /** Ohne Kurse gibt es keine Karten, dann sagt die Seite, warum. */
  protected readonly ready = computed(() => this.view()?.worlds.some((w) => w.index || w.assets.length || w.score !== null) ?? false);
  protected readonly groups = computed(() => {
    const { up, mixed, down } = balance(this.view()?.worlds ?? []);
    return [
      { id: 'good', icon: 'arrow_upward', word: 'Lage gut', names: up }, { id: 'neutral', icon: 'remove', word: 'Gemischt', names: mixed }, { id: 'bad', icon: 'arrow_downward', word: 'Lage schlecht', names: down },
    ].filter((g) => g.names.length);
  });

  protected refresh(): void {
    this.feed.refresh();
  }
}
