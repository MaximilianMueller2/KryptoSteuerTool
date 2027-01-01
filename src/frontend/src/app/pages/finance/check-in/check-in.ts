import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ReviewSlot, ReviewSpan } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';
import { slotOf, worthOf } from './check-in-view';

export interface ReviewDone { span: ReviewSpan; done: boolean }

/** Bleibe ich dran? Was sich regelmäßig anzusehen lohnt, soweit möglich schon von der App geprüft. */
@Component({ selector: 'ks-check-in', imports: [MatButtonModule, MatIconModule, RouterLink], templateUrl: './check-in.html', styleUrl: './check-in.scss' })
export class CheckIn {
  readonly reviews = input.required<ReviewSlot[]>();
  /** Ein Hinweis führt hierher; dann steht das Fällige offen. */
  readonly wanted = input(false);
  readonly busy = input(false);
  readonly finished = output<ReviewDone>();

  protected readonly euros = euros;
  protected readonly slots = computed(() => this.reviews().map(slotOf));
  /** Der längste bekannte Zeitraum steht vorn, der kürzere dahinter. */
  protected readonly worth = computed(() => [...this.reviews()].reverse().flatMap((r) => (r.worth ? [worthOf(r.worth, r.span)] : [])));
  protected readonly anyNew = computed(() => this.worth().find((w) => w.caution)?.caution ?? null);
  /** Eigene Wahl; neue Daten klappen nichts auf oder zu. */
  private readonly own = signal<Partial<Record<ReviewSpan, boolean>>>({});
  private readonly first = computed(() => (this.wanted() ? this.reviews().find((r) => r.due)?.span : null) ?? null);
  protected readonly isOpen = (span: ReviewSpan): boolean => this.own()[span] ?? span === this.first();

  protected toggle(span: ReviewSpan, event: Event): void {
    event.preventDefault();
    const open = !this.isOpen(span);
    this.own.update((o) => ({ ...o, [span]: open }));
  }

  protected finish(span: ReviewSpan): void {
    // Erledigtes klappt zu, das Nächste folgt von selbst.
    this.own.set({ [span]: false });
    this.finished.emit({ span, done: true });
  }
}
