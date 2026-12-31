import { Component, ElementRef, OnInit, afterNextRender, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute } from '@angular/router';
import { errorMessage } from '../../../core/api/ks-api';
import { NewsTopic } from '../../../core/api/news-api';
import { SocialApi, SocialView } from '../../../core/api/social-api';
import { newsFeed } from '../../../core/news/news-feed';
import { NewsItems } from '../../../core/news/news-items/news-items';
import { TOPICS } from '../../../core/news/news-readings';
import { SocialSetup } from '../social-setup/social-setup';

/** So viele Beiträge stehen da, bevor jemand mehr sehen will. */
const FIRST = 8;

type Filter = NewsTopic | 'all' | 'opinions';

/** Neueste Mitteilungen von Notenbanken, Beiträge ausgewählter Kanäle auf Telegram und Konten auf X, nach Thema sortierbar; Meinungen und Werbung stehen getrennt. */
@Component({
  selector: 'ks-social-feed',
  imports: [MatButtonModule, MatIconModule, NewsItems, SocialSetup],
  templateUrl: './social-feed.html',
  styleUrl: './social-feed.scss',
})
export class SocialFeed implements OnInit {
  private readonly api = inject(SocialApi);

  protected readonly view = signal<SocialView | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly setup = signal(false);
  protected readonly all = signal(false);
  private readonly feed = newsFeed(signal('BTC'));
  protected readonly news = this.feed.view;
  protected readonly filter = signal<Filter>('all');
  private readonly items = computed(() => this.news()?.items ?? []);
  /** Nur Themen, zu denen es etwas gibt; „Meinungen“ zuletzt. */
  protected readonly filters = computed(() => {
    const news = this.items().filter((i) => i.isNews);
    const topics = (Object.keys(TOPICS) as NewsTopic[]).map((id) => ({ id: id as Filter, label: TOPICS[id].label, count: news.filter((i) => i.topic === id).length }));
    return [{ id: 'all' as Filter, label: 'Alle Nachrichten', count: news.length }, ...topics, { id: 'opinions' as Filter, label: 'Meinungen & Werbung', count: this.items().length - news.length }].filter((f) => f.count > 0 || f.id === 'all');
  });
  private readonly picked = computed(() => this.items().filter((i) => (this.filter() === 'opinions' ? !i.isNews : i.isNews && (this.filter() === 'all' || i.topic === this.filter()))));
  protected readonly posts = computed(() => this.picked().slice(0, this.all() ? undefined : FIRST));
  protected readonly more = computed(() => this.picked().length - this.posts().length);

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    // „X verbinden“ auf der Prognose führt direkt hierher.
    if (inject(ActivatedRoute).snapshot.fragment === 'x') {
      this.setup.set(true);
      afterNextRender(() => host.scrollIntoView?.({ block: 'start' }));
    }
  }

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.api.refresh().subscribe({
      next: (v) => {
        this.view.set(v);
        this.error.set(null);
        this.feed.reload();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
