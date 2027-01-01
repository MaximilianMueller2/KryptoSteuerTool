import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Subscription } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { KnowledgeApi, KnowledgeView } from '../../../core/api/knowledge-api';
import { errorMessage } from '../../../core/api/ks-api';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { followUp } from '../../../core/live/follow-up';
import { remembered } from '../../../core/live/remembered';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { CLASSES, linesOf, percent, rowsOf, times } from '../knowledge-view';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

const PATIENCE = 20;
const month = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric', timeZone: 'UTC' });

/** Was Anlageklassen früher brachten und wie tief sie fielen, für jeden Leser gleich. Die Seite kennt keine eigenen Daten, wählt nichts vor und empfiehlt nichts. */
@Component({ selector: 'ks-knowledge-page', imports: [PageInfo, Alert, MatButtonModule, MatIconModule, MatProgressBarModule, NextPage, TimeChart], templateUrl: './knowledge-page.html', styleUrl: './knowledge-page.scss' })
export class KnowledgePage {
  private readonly api = inject(KnowledgeApi);
  protected readonly view = remembered<KnowledgeView>('knowledge');
  /** So oft kam die Antwort, dass noch Kurse fehlen. */
  private readonly asked = signal(0);
  protected readonly waiting = computed(() => this.asked() > 0);
  /** Nachgefragt wird rund 40 Sekunden lang; danach entscheidet der Leser, sonst liefe der Balken für immer. */
  protected readonly stuck = computed(() => this.asked() > PATIENCE);
  protected readonly error = signal<string | null>(null);

  protected readonly classes = CLASSES;
  protected readonly percent = percent;
  protected readonly times = times;
  protected readonly monthOf = (day: string): string => month.format(new Date(`${day}T00:00:00Z`));
  protected readonly rows = computed(() => (this.view() ? rowsOf(this.view()!.mixes) : []));
  protected readonly lines = computed(() => (this.view() ? linesOf(this.view()!.mixes) : []));

  private readonly take = followUp<KnowledgeView | null>((v) => v === null, () => this.api.get(), (v) => {
    if (v) this.view.set(v);
    this.asked.update((n) => (v ? 0 : n + 1));
  });
  private request?: Subscription;

  constructor() {
    this.load();
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
  }

  protected load(): void {
    this.asked.set(0);
    this.error.set(null);
    this.request?.unsubscribe();
    this.request = this.api.get().subscribe({ next: this.take, error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
