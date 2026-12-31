import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { PaymentCategory, SpendingView } from '../../../core/api/finance-api';
import { OverviewStore } from '../../../core/stores/overview-store';
import { ShopSort } from '../shop-sort/shop-sort';
import { Assignment } from '../category-list/category-list';
import { CATEGORIES, exactEur, INFO, NOT_SPENT } from '../spending-view';
import { guessedRows, totalText, UnclearRow, unclearRows } from './unclear-view';

/** So viele Fragen stehen zuerst da. */
const FIRST = 5;

/** „Was war das?“: Ausgaben, die nur der Nutzer kennt, darunter zum Nachsehen, was die App selbst eingeschätzt hat. Eine Antwort gilt für den ganzen Laden und für immer, bei Menschen nur für diese Zahlung. */
@Component({ selector: 'ks-unclear', imports: [NgTemplateOutlet, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, ShopSort], templateUrl: './unclear.html', styleUrl: './unclear.scss' })
export class Unclear {
  readonly view = input.required<SpendingView>();
  readonly busy = input(false);
  readonly assigned = output<Assignment>();
  /** Die KI hat zugeordnet; die Zahlungen sind neu zu laden. */
  readonly sorted = output();

  protected readonly spent = CATEGORIES.filter((c) => !NOT_SPENT.includes(c.id) && c.id !== 'Unknown' && c.id !== 'Other');
  protected readonly eur = exactEur;
  private readonly overview = inject(OverviewStore).overview;
  private readonly accounts = computed(() => new Map((this.overview()?.accountStats ?? []).map((a) => [a.id, a.name])));
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  private readonly answered = signal<ReadonlySet<string>>(new Set());
  private readonly byAi = signal(false);
  protected readonly full = signal(false);
  protected readonly allGuesses = signal(false);
  protected readonly changing = signal<string | null>(null);
  protected readonly naming = signal<string | null>(null);

  private readonly all = computed(() => unclearRows(this.view().payments, this.accounts(), this.answered(), this.byAi()));
  protected readonly rows = computed(() => (this.full() ? this.all() : this.all().slice(0, FIRST)));
  protected readonly more = computed(() => this.all().length - this.rows().length);
  private readonly open = computed(() => this.all().filter((r) => r.category === 'Unknown'));
  protected readonly summary = computed(() => (this.open().length ? `${this.open().length === 1 ? '1 Ausgabe' : `${this.open().length} Ausgaben`} über zusammen ${totalText(this.open())}` : null));

  private readonly guessed = computed(() => guessedRows(this.view().payments, this.accounts(), this.answered()));
  protected readonly guesses = computed(() => (this.allGuesses() ? this.guessed() : this.guessed().slice(0, 2 * FIRST)));
  protected readonly moreGuesses = computed(() => this.guessed().length - this.guesses().length);
  protected readonly guessSummary = computed(() => totalText(this.guessed()));

  protected takeSorted(): void {
    this.byAi.set(true);
    this.sorted.emit();
  }

  protected labelOf(id: PaymentCategory): string {
    return INFO.get(id)!.label;
  }

  protected searchOf(name: string): string {
    return `https://duckduckgo.com/?q=${encodeURIComponent(name)}`;
  }

  protected answer(r: UnclearRow, category: PaymentCategory): void {
    this.answered.update((a) => new Set([...a, r.key]));
    this.changing.set(null);
    this.assigned.emit({ payment: r.payment, category, all: r.all, ...(r.same ? { same: true } : {}) });
  }

  protected rename(r: UnclearRow, name: string): void {
    this.naming.set(null);
    this.assigned.emit({ payment: r.payment, category: r.category, all: r.all, ...(r.same ? { same: true } : {}), name: name.trim() });
  }
}
