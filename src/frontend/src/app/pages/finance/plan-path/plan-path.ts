import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { IdeasView, SpendingView } from '../../../core/api/finance-api';
import { pathOf } from './plan-path-view';

/** Sagt auf einen Blick, wie man mit dem Finanzplan arbeitet, und führt auf die Seite dazu. */
@Component({ selector: 'ks-plan-path', imports: [MatIconModule, RouterLink], templateUrl: './plan-path.html', styleUrl: './plan-path.scss' })
export class PlanPath {
  readonly view = input.required<SpendingView>();
  readonly ideas = input<IdeasView | null>(null);
  protected readonly steps = computed(() => pathOf(this.view(), this.ideas()));
}
