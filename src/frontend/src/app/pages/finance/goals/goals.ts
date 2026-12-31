import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { BudgetView, GoalInput, GoalState } from '../../../core/api/finance-api';
import { OverviewStore } from '../../../core/stores/overview-store';
import { entryId } from '../../../core/navigation/sub-page';
import { euros, goalText } from '../budget/budget-view';
import { GoalForm } from '../goal-form/goal-form';

/** Sparziele mit Stand, nötigem Betrag im Monat und der Antwort, ob er zum freien Geld passt. */
@Component({ selector: 'ks-goals', imports: [GoalForm, MatButtonModule, MatIconModule], templateUrl: './goals.html', styleUrl: './goals.scss' })
export class Goals {
  private readonly overview = inject(OverviewStore);
  readonly view = input.required<BudgetView>();
  readonly busy = input(false);
  readonly saved = output<GoalInput>();
  readonly removed = output<string>();

  protected readonly euros = euros;
  protected readonly entryId = entryId;
  // Eigene Eingabe; neue Daten setzen sie nie zurück.
  protected readonly editing = signal<GoalInput | null>(null);
  protected readonly removing = signal<string | null>(null);

  private readonly accounts = computed(() => this.overview.overview()?.accountStats ?? []);
  protected readonly rows = computed(() => this.view().goals.map((g) => ({
    ...g, id: g.goal.id, ...goalText(g, this.view().free !== null), account: this.accounts().find((a) => a.id === g.goal.accountId)?.name ?? null,
    percent: g.saved === null ? 0 : Math.max(0, Math.min(100, (g.saved / g.goal.target) * 100)),
  })));
  /** Konten, die noch zu keinem anderen Ziel gehören. */
  protected readonly choices = computed(() => {
    const taken = this.view().goals.filter((g) => g.goal.id !== this.editing()?.id).map((g) => g.goal.accountId);
    return this.accounts().filter((a) => !taken.includes(a.id)).map((a) => ({ id: a.id, name: a.name }));
  });

  protected add(): void {
    this.editing.set({ id: null, name: '', target: 0, by: null, saved: 0, accountId: null });
  }

  protected edit({ goal: { id, name, target, by, saved, accountId } }: GoalState): void {
    this.removing.set(null);
    this.editing.set({ id, name, target, by, saved, accountId });
  }

  protected save(goal: GoalInput): void {
    this.saved.emit(goal);
    this.editing.set(null);
  }

  protected remove(id: string): void {
    this.removed.emit(id);
    this.removing.set(null);
  }
}
