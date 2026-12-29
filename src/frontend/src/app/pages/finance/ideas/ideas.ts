import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { NgTemplateOutlet } from '@angular/common';
import { Idea, IdeasView } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { formatEur } from '../../../core/charts/scales';
import { Dismissal } from '../regular/regular';
import { acceptedTitle, isMeasured, outcomeOf, textOf } from './ideas-view';

export interface Acceptance { id: string; accepted: boolean }

/** So viele stehen offen da; der Rest klappt auf. */
const SHOWN = 3;

/** Vorschläge nach ihrer Wirkung und was die umgesetzten gebracht haben. */
@Component({ selector: 'ks-ideas', imports: [MatButtonModule, MatIconModule, NgTemplateOutlet, RouterLink], templateUrl: './ideas.html', styleUrl: './ideas.scss' })
export class Ideas {
  readonly view = input.required<IdeasView>();
  readonly accounts = input<readonly AccountStats[]>([]);
  readonly busy = input(false);
  readonly accepted = output<Acceptance>();
  readonly dismissed = output<Dismissal>();

  protected readonly isMeasured = isMeasured;
  protected readonly outcomeOf = outcomeOf;
  protected readonly acceptedTitle = acceptedTitle;
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly open = signal<string | null>(null);

  private readonly exchanges = computed(() => new Set(this.accounts().filter((a) => a.type === 'Exchange').map((a) => a.id)));
  protected readonly items = computed(() => this.view().open.map((idea) => ({ idea, text: this.text(idea) })));
  protected readonly top = computed(() => this.items().slice(0, SHOWN));
  protected readonly rest = computed(() => this.items().slice(SHOWN));
  protected readonly hidden = computed(() => this.view().hidden.map((idea) => ({ idea, text: this.text(idea) })));
  protected readonly saved = computed(() => {
    const sum = this.view().accepted.reduce((s, a) => s + (a.saved ?? 0), 0);
    return sum > 0 ? formatEur(sum) : null;
  });

  private text(idea: Idea) {
    return textOf(idea, !!idea.accountId && this.exchanges().has(idea.accountId));
  }

  protected follow(id: string, event: Event): void {
    const open = (event.target as HTMLDetailsElement).open;
    if (open) this.open.set(id);
    else if (this.open() === id) this.open.set(null);
  }
}
