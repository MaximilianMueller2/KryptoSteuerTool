import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { NewsItem } from '../../api/news-api';
import { TONES, TOPICS, ago, direction, moveText, withoutFlags } from '../news-readings';

/** Liste von Meldungen: Thema, übliche Lesart und was der Kurs seither gemacht hat. `full` bietet den ganzen Beitrag an. */
@Component({ selector: 'ks-news-items', imports: [MatIconModule], templateUrl: './news-items.html', styleUrl: './news-items.scss' })
export class NewsItems {
  readonly items = input.required<NewsItem[]>();
  readonly full = input(false);

  protected readonly rows = computed(() => this.items().map((i) => ({
    ...i, title: withoutFlags(i.title), about: TOPICS[i.topic], reading: TONES[i.tone], age: ago(i.atUtc), moved: moveText(i), color: ['down', '', 'up'][direction(i.move?.percent ?? 0) + 1],
    from: [i.name, ...i.also].join(', '), more: i.more.map((m) => ({ ...m, title: withoutFlags(m.title), age: ago(m.atUtc) })), moreLabel: i.more.length === 1 ? 'Eine weitere Meldung dazu' : `${i.more.length} weitere Meldungen dazu`, rest: this.full() && i.text.length > i.title.length + 60 ? i.text.replace(/\n\s*\n/g, '\n') : null,
  })));
}
