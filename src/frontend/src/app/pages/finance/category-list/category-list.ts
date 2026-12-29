import { DatePipe } from '@angular/common';
import { Component, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { Payment, PaymentCategory } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';
import { CATEGORIES, CategoryRow } from '../spending-view';

export interface Assignment { payment: Payment; category: PaymentCategory | null; all: boolean }

/** So viele Zahlungen stehen zuerst da. */
const FIRST = 15;

/** Kategorien als Balken; aufgeklappt ihre Zahlungen, die sich dort anders zuordnen lassen. */
@Component({
  selector: 'ks-category-list',
  imports: [DatePipe, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatSelectModule],
  templateUrl: './category-list.html',
  styleUrl: './category-list.scss',
})
export class CategoryList {
  readonly rows = input.required<CategoryRow[]>();
  readonly busy = input(false);
  readonly assigned = output<Assignment>();

  protected readonly categories = CATEGORIES;
  protected readonly eur = formatEur;
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  private readonly open = signal<ReadonlySet<PaymentCategory>>(new Set());
  private readonly full = signal<ReadonlySet<PaymentCategory>>(new Set());
  protected readonly editing = signal<string | null>(null);
  protected readonly draft = signal<{ category: PaymentCategory; all: boolean }>({ category: 'Other', all: true });

  protected isOpen(id: PaymentCategory): boolean {
    return this.open().has(id);
  }

  protected follow(id: PaymentCategory, event: Event): void {
    const open = (event.target as HTMLDetailsElement).open;
    if (open !== this.isOpen(id)) this.open.update((o) => new Set(open ? [...o, id] : [...o].filter((x) => x !== id)));
  }

  protected shown(row: CategoryRow): Payment[] {
    return this.full().has(row.id) ? row.payments : row.payments.slice(0, FIRST);
  }

  protected showAll(id: PaymentCategory): void {
    this.full.update((f) => new Set([...f, id]));
  }

  protected edit(p: Payment): void {
    this.editing.set(this.editing() === p.id ? null : p.id);
    this.draft.set({ category: p.category, all: p.merchant !== null && p.basis !== 'ThisPayment' });
  }

  protected save(p: Payment, category: PaymentCategory | null): void {
    this.assigned.emit({ payment: p, category, all: p.merchant !== null && this.draft().all });
    this.editing.set(null);
  }

  /** Eigene Angaben lassen sich zurücknehmen. */
  protected own(p: Payment): boolean {
    return p.basis === 'ThisPayment' || p.basis === 'Merchant';
  }
}
