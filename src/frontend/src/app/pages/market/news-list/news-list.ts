import { Component, computed, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MarketView } from '../../../core/api/market-api';
import { ago } from '../../../core/news/news-readings';
import { tidyTitle } from '../../../core/news/tidy-title';

/** So viele stehen sofort da. */
const FIRST = 8;

/** Aktuelle Schlagzeilen aus Krypto und Weltwirtschaft, jede für sich wie unter „Aktuelle Meldungen“. */
@Component({ selector: 'ks-news-list', imports: [MatButtonModule], templateUrl: './news-list.html', styleUrl: './news-list.scss' })
export class NewsList {
  readonly view = input.required<MarketView>();
  protected readonly all = signal(false);
  protected readonly rows = computed(() => this.view().news.slice(0, this.all() ? undefined : FIRST).map((n) => ({ url: n.url, title: tidyTitle(n.title), source: n.source, age: ago(n.atUtc) })));
  protected readonly more = computed(() => this.view().news.length - this.rows().length);
}
