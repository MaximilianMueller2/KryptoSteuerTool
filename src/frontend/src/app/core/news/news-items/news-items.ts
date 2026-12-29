import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { NewsItem } from '../../api/news-api';
import { TONES, TOPICS, ago, direction, moveText, withoutFlags } from '../news-readings';

/** Liste von Meldungen: Thema, übliche Lesart und was der Kurs seither gemacht hat. `held` hebt eigene Coins hervor, `full` bietet den ganzen Beitrag an. */
@Component({ selector: 'ks-news-items', imports: [MatIconModule], templateUrl: './news-items.html', styleUrl: './news-items.scss' })
export class NewsItems {
  readonly items = input.required<NewsItem[]>();
  readonly held = input<string[]>([]);
  readonly full = input(false);

  protected readonly rows = computed(() => this.items().map((i) => ({
    ...i, title: withoutFlags(i.title), about: TOPICS[i.topic], reading: TONES[i.tone], age: ago(i.atUtc), moved: moveText(i), color: ['down', '', 'up'][direction(i.move?.percent ?? 0) + 1], yours: i.coins.filter((c) => this.held().includes(c)),
    from: [i.name, ...i.also].join(', '), rest: this.full() && i.text.length > i.title.length + 60 ? i.text.replace(/\n\s*\n/g, '\n') : null,
  })));
}
