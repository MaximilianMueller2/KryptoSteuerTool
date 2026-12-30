import { Component, Injector, computed, inject, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { newsFeed } from '../../../core/news/news-feed';
import { headlines, mood } from '../../../core/news/news-readings';

/** So viele Meldungen zeigt das Fenster; alle weiteren stehen unter „Markt“. */
const SHOWN = 12;

/** Meldungen als eine Zeile: wie viele und wohin sie deuten. Schlagzeilen und Quellen stehen im Fenster dahinter. */
@Component({ selector: 'ks-news-tile', imports: [MatIconModule], templateUrl: './news-tile.html', styleUrl: './news-tile.scss' })
export class NewsTile {
  private readonly injector = inject(Injector);
  protected readonly view = newsFeed(signal('BTC')).view;
  private readonly items = computed(() => headlines(this.view()?.items ?? [], SHOWN));
  protected readonly line = computed(() => {
    const v = this.view();
    if (!v) return null;
    const { good, bad, open } = v.balance;
    const count = good + bad + open;
    if (count) return `${count === 1 ? '1 Meldung' : `${count} Meldungen`} in 48 Stunden · für Kurse ${mood(v.balance).word}`;
    return this.items().length ? 'In den letzten 48 Stunden nichts Neues' : null;
  });
  protected readonly any = computed(() => this.items().length > 0);

  protected async open(): Promise<void> {
    const { openNews } = await import('../../../core/news/news-sheet/open');
    openNews(this.injector, this.items);
  }
}
