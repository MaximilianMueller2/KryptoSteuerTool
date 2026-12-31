import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Payment, PaymentCategory } from '../../../core/api/finance-api';
import { OverviewStore } from '../../../core/stores/overview-store';
import { formatEur } from '../../../core/charts/scales';
import { CATEGORIES, CategoryRow, detailOf, exactEur, shopsOf, titleOf } from '../spending-view';

export interface Assignment { payment: Payment; category: PaymentCategory | null; all: boolean; /** Gilt für denselben Betrag an denselben Empfänger. */ same?: boolean; /** Eigener Name; leer nimmt ihn zurück, ohne Angabe bleibt er. */ name?: string }

/** So viele Läden oder Zahlungen stehen zuerst da. */
const FIRST = 15;

/** Kategorien als Balken; aufgeklappt ihre Zahlungen, je Laden zusammengefasst oder nach Datum. Dort lassen sie sich anders zuordnen. */
@Component({
  selector: 'ks-category-list',
  imports: [DatePipe, FormsModule, NgTemplateOutlet, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
  templateUrl: './category-list.html',
  styleUrl: './category-list.scss',
})
export class CategoryList {
  readonly rows = input.required<CategoryRow[]>();
  readonly busy = input(false);
  readonly assigned = output<Assignment>();

  protected readonly categories = CATEGORIES;
  protected readonly eur = formatEur;
  protected readonly first = FIRST;
  protected readonly title = (p: Payment) => titleOf(p);
  private readonly overview = inject(OverviewStore).overview;
  private readonly accounts = computed(() => new Map((this.overview()?.accountStats ?? []).map((a) => [a.id, a.name])));
  protected readonly detail = (p: Payment) => detailOf(p, this.accounts());
  /** Gespartes steht mit dem Betrag da, der dazukam; sonst zählt die Sicht des Kontos. */
  protected readonly signed = (id: PaymentCategory, amount: number) => (id === 'Saving' ? formatEur(-amount) : (amount > 0 ? '+' : '') + formatEur(amount));
  protected readonly groups = computed(() => new Map(this.rows().map((r) => [r.id, shopsOf(r.payments, formatEur, this.accounts())])));
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  private readonly open = signal<ReadonlySet<PaymentCategory>>(new Set());
  private readonly full = signal<ReadonlySet<PaymentCategory>>(new Set());
  private readonly openShops = signal<ReadonlySet<string>>(new Set());
  protected readonly byShop = signal(true);
  protected readonly editing = signal<string | null>(null);
  protected readonly draft = signal<{ category: PaymentCategory; all: boolean; name: string }>({ category: 'Other', all: true, name: '' });

  protected isOpen(id: PaymentCategory): boolean {
    return this.open().has(id);
  }

  protected follow(id: PaymentCategory, event: Event): void {
    const open = (event.target as HTMLDetailsElement).open;
    if (open !== this.isOpen(id)) this.open.update((o) => new Set(open ? [...o, id] : [...o].filter((x) => x !== id)));
  }

  protected isShopOpen(id: PaymentCategory, shop: string): boolean {
    return this.openShops().has(`${id}|${shop}`);
  }

  protected followShop(id: PaymentCategory, shop: string, event: Event): void {
    const open = (event.target as HTMLDetailsElement).open;
    const key = `${id}|${shop}`;
    if (open !== this.openShops().has(key)) this.openShops.update((o) => new Set(open ? [...o, key] : [...o].filter((x) => x !== key)));
  }

  protected isFull(id: PaymentCategory): boolean {
    return this.full().has(id);
  }

  protected cut<T>(id: PaymentCategory, list: T[]): T[] {
    return this.isFull(id) ? list : list.slice(0, FIRST);
  }

  protected showAll(id: PaymentCategory): void {
    this.full.update((f) => new Set([...f, id]));
  }

  protected edit(p: Payment): void {
    this.editing.set(this.editing() === p.id ? null : p.id);
    this.draft.set({ category: p.category, all: p.merchant !== null && p.basis !== 'ThisPayment' && (!p.private || !!p.series), name: p.named ? titleOf(p) : '' });
  }

  protected save(p: Payment, category: PaymentCategory | null): void {
    const name = this.draft().name.trim();
    const all = p.merchant !== null && this.draft().all;
    this.assigned.emit({ payment: p, category, all: all && !p.series, ...(all && p.series ? { same: true } : {}), ...(name === (p.named ? titleOf(p) : '') ? {} : { name }) });
    this.editing.set(null);
  }

  /** An einen Menschen kann jede Zahlung etwas anderes sein; bei einer Reihe gilt die Antwort nur für diesen Betrag. */
  protected forAll(p: Payment): string {
    const count = p.alike > 1 ? ` (${p.alike} Zahlungen)` : '';
    return p.series ? `Für jede Zahlung über ${exactEur(-p.amount)} an „${titleOf(p)}“, auch künftige` : `Für alle bei „${titleOf(p)}“${count}, auch künftige`;
  }

  /** Eigene Angaben lassen sich zurücknehmen. */
  protected own(p: Payment): boolean {
    return p.basis === 'ThisPayment' || p.basis === 'Merchant';
  }
}
