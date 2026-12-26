import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { MarketView } from '../../../core/api/market-api';

/** Aktuelle Schlagzeilen aus Krypto und Weltwirtschaft. */
@Component({ selector: 'ks-news-list', imports: [DatePipe], templateUrl: './news-list.html', styleUrl: './news-list.scss' })
export class NewsList {
  readonly view = input.required<MarketView>();
}
