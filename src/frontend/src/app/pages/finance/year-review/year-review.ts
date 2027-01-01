import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { SpendingView } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';
import { nameOf, yearFigures, yearHeadline, yearReviewOf, yearsOf } from './year-view';

/** So viele Kategorien stehen offen; der Rest klappt auf. */
const OPEN = 6;

/** Rückblick auf ein Jahr: ein Satz, drei Zahlen, wofür das Geld ging, und alle Jahre nebeneinander. */
@Component({ selector: 'ks-year-review', imports: [NgTemplateOutlet, MatButtonModule, MatIconModule], templateUrl: './year-review.html', styleUrls: ['../review/review.scss', './year-review.scss'] })
export class YearReviewPanel {
  readonly view = input.required<SpendingView>();

  protected readonly euros = euros;
  protected readonly nameOf = nameOf;
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly own = signal<string | null>(null);
  protected readonly years = computed(() => yearsOf(this.view()));
  private readonly index = computed(() => { const i = this.years().findIndex((y) => y.year === this.own()); return i < 0 ? this.years().length - 1 : i; });
  protected readonly older = computed(() => this.years()[this.index() - 1]?.year ?? null);
  protected readonly newer = computed(() => this.years()[this.index() + 1]?.year ?? null);
  protected readonly review = computed(() => (this.years().length ? yearReviewOf(this.years(), this.years()[this.index()].year) : null));
  protected readonly headline = computed(() => this.review() && yearHeadline(this.review()!));
  protected readonly figures = computed(() => (this.review() ? yearFigures(this.review()!) : []));
  protected readonly top = computed(() => this.review()?.categories.slice(0, OPEN) ?? []);
  protected readonly rest = computed(() => this.review()?.categories.slice(OPEN) ?? []);
}
