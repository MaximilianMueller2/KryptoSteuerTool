import { MarketWords } from '../../../core/navigation/market-words/market-words';
import { Component, computed } from '@angular/core';
import { NAV_AREAS } from '../../../core/navigation/areas';
import { PageView, currentView } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { ClassCard } from '../class-card/class-card';
import { MarketBars } from '../market-bars/market-bars';
import { marketFeed } from '../market-feed';
import { MarketStatus } from '../market-status/market-status';
import { NewsList } from '../news-list/news-list';
import { SocialFeed } from '../social-feed/social-feed';
import { ChartStyle } from '../../../core/charts/chart-style/chart-style';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

const VIEWS: PageView[] = [{ id: 'maerkte', label: 'Vergleich' }, { id: 'meldungen', label: 'Meldungen', question: 'Was ist gerade passiert? Beiträge und Schlagzeilen gehen nicht in die Lage ein.' }];

/** Einstieg in den Markt: Krypto, Aktien und Rohstoffe nebeneinander, dazu die Meldungen. */
@Component({
  selector: 'ks-market-overview',
  imports: [PageInfo, ChartStyle, ClassCard, MarketBars, MarketStatus, MarketWords, NewsList, NextPage, SocialFeed, ViewTabs],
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
  protected readonly classes = NAV_AREAS.find((a) => a.id === 'market')!.classes!;

  protected refresh(): void {
    this.feed.refresh();
  }
}
