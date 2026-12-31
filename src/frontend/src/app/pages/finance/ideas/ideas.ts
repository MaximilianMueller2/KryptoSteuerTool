import { Component, computed, input, linkedSignal, model, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { NgTemplateOutlet } from '@angular/common';
import { Idea, IdeasView } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { formatEur } from '../../../core/charts/scales';
import { entryId } from '../../../core/navigation/sub-page';
import { euros } from '../budget/budget-view';
import { IdeaProofPanel } from '../idea-proof/idea-proof';
import { NewHabit, OwnHabit } from '../own-habit/own-habit';
import { Dismissal } from '../regular/regular';
import { acceptedTitle, isMeasured, outcomeOf, textOf } from './ideas-view';
import { leversOf } from './levers-view';

export interface Acceptance { id: string; accepted: boolean }

/** So viele stehen offen da; der Rest klappt auf. */
const SHOWN = 3;

/** Vorschläge nach ihrer Wirkung, jeder mit den Zahlungen dahinter, und was die umgesetzten gebracht haben. Ein Haken rechnet nur in der Vorausschau mit und speichert nichts. */
@Component({ selector: 'ks-ideas', imports: [IdeaProofPanel, MatButtonModule, MatCheckboxModule, MatIconModule, NgTemplateOutlet, OwnHabit, RouterLink], templateUrl: './ideas.html', styleUrl: './ideas.scss' })
export class Ideas {
  readonly view = input.required<IdeasView>();
  readonly accounts = input<readonly AccountStats[]>([]);
  readonly busy = input(false);
  /** Vorschlag, um den es laut Adresse geht: Er steht gleich offen da. */
  readonly wanted = input<string | null>(null);
  /** Es gibt eine Vorausschau, in der die Vorschläge mitrechnen. */
  readonly counting = input(false);
  /** Bankumsätze sind da; dann lässt sich auch Eigenes eintragen. */
  readonly habits = input(false);
  /** Abgewähltes; so ist ein neuer Vorschlag von selbst dabei. */
  readonly off = model<readonly string[]>([]);
  readonly added = output<NewHabit>();
  readonly removed = output<string>();
  readonly accepted = output<Acceptance>();
  readonly dismissed = output<Dismissal>();

  protected readonly isMeasured = isMeasured;
  protected readonly outcomeOf = outcomeOf;
  protected readonly acceptedTitle = acceptedTitle;
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly open = linkedSignal(() => this.wanted());
  protected readonly entryId = entryId;
  protected readonly euros = euros;
  protected readonly levers = computed(() => new Map(leversOf(this.view()).map((l) => [l.id, l])));
  protected readonly isOn = (id: string): boolean => !this.off().includes(id);
  protected readonly sum = computed(() => [...this.levers().values()].filter((l) => this.isOn(l.id)).reduce((s, l) => s + l.perMonth, 0));

  private readonly exchanges = computed(() => new Set(this.accounts().filter((a) => a.type === 'Exchange').map((a) => a.id)));
  protected readonly items = computed(() => this.view().open.map((idea) => ({ idea, text: this.text(idea) })));
  protected readonly top = computed(() => this.items().slice(0, SHOWN));
  protected readonly rest = computed(() => this.items().slice(SHOWN));
  protected readonly restWanted = computed(() => this.rest().some((x) => x.idea.id === this.wanted()));
  protected readonly hidden = computed(() => this.view().hidden.map((idea) => ({ idea, text: this.text(idea) })));
  protected readonly saved = computed(() => {
    const sum = this.view().accepted.reduce((s, a) => s + (a.saved ?? 0), 0);
    return sum > 0 ? formatEur(sum) : null;
  });

  private text(idea: Idea) {
    return textOf(idea, !!idea.accountId && this.exchanges().has(idea.accountId));
  }

  protected count(id: string, on: boolean): void {
    this.off.update((o) => (on ? o.filter((x) => x !== id) : [...o, id]));
  }

  protected follow(id: string, event: Event): void {
    const open = (event.target as HTMLDetailsElement).open;
    if (open) this.open.set(id);
    else if (this.open() === id) this.open.set(null);
  }
}
