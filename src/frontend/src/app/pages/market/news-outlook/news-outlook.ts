import { Component, computed, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { newsFeed } from '../../../core/news/news-feed';
import { NewsItems } from '../../../core/news/news-items/news-items';
import { aftermath, mood, newsOf } from '../../../core/news/news-readings';

const FIRST = 3;

/** Nachrichten in der Prognose: was gerade gemeldet wird, wie der Kurs reagiert hat und was früher auf solche Bewegungen folgte. */
@Component({ selector: 'ks-news-outlook', imports: [MatIconModule, NewsItems, RouterLink], templateUrl: './news-outlook.html', styleUrl: './news-outlook.scss' })
export class NewsOutlook {
  readonly symbol = input.required<string>();
  readonly name = input.required<string>();

  protected readonly all = signal(false);
  protected readonly view = newsFeed(this.symbol).view;
  private readonly relevant = computed(() => newsOf(this.view()?.items ?? [], this.symbol()));
  protected readonly items = computed(() => this.relevant().slice(0, this.all() ? undefined : FIRST));
  protected readonly more = computed(() => this.relevant().length - this.items().length);
  protected readonly mood = computed(() => (this.view() ? { ...mood(this.view()!.balance), ...this.view()!.balance } : null));
  protected readonly after = computed(() => (this.view()?.reaction ? aftermath(this.view()!.reaction!) : null));
  protected readonly record = computed(() => {
    const r = this.view()?.record;
    return r && { ...r, share: Math.min(100, (r.days / r.needed) * 100), counts: r.days >= r.needed };
  });
}
