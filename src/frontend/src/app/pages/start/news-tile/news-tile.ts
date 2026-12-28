import { Component, computed, input, signal } from '@angular/core';
import { newsFeed } from '../../../core/news/news-feed';
import { NewsItems } from '../../../core/news/news-items/news-items';
import { headlines, mood } from '../../../core/news/news-readings';
import { Tile } from '../tile/tile';

const SHOWN = 4;

/** Die wichtigsten Meldungen der letzten drei Tage. Meinungen und Werbung bleiben weg, eigene Coins gehen vor. */
@Component({ selector: 'ks-news-tile', imports: [NewsItems, Tile], templateUrl: './news-tile.html', styleUrl: './news-tile.scss' })
export class NewsTile {
  readonly held = input<string[]>([]);
  private readonly feed = newsFeed(signal('BTC'));
  protected readonly view = this.feed.view;
  protected readonly items = computed(() => headlines(this.view()?.items ?? [], this.held(), SHOWN));
  protected readonly mood = computed(() => {
    const b = this.view()?.balance;
    return b && b.good + b.bad + b.open > 0 ? { ...mood(b), good: b.good, bad: b.bad } : null;
  });
}
