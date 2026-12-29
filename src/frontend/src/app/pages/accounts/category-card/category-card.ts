import { Component, computed, input, output } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { formatEur } from '../../../core/charts/scales';
import { platformLabel, providerOf } from '../account-catalog';
import { AccountCategory } from '../account-categories';
import { ProviderLogo } from '../provider-logo/provider-logo';

/** Aufklappbare Karte einer Kategorie. Die Kontokarten kommen als Inhalt von der Seite. */
@Component({
  selector: 'ks-category-card',
  imports: [DatePipe, RouterLink, MatIconModule, ProviderLogo],
  templateUrl: './category-card.html',
  styleUrl: './category-card.scss',
  host: { '[class.open]': 'open()' },
})
export class CategoryCard {
  readonly category = input.required<AccountCategory>();
  readonly open = input(false);
  readonly toggled = output<boolean>();

  protected readonly eur = formatEur;
  protected readonly count = computed(() => this.category().accounts.length + this.category().entries.length);
  /** Was drin ist, solange die Karte zu ist. */
  protected readonly inside = computed(() => [
    ...this.category().accounts.map((a) => ({ key: a.id, name: a.name, provider: platformLabel(a.platform, a.type) || a.name, logo: providerOf(a.platform, a.type).logo, account: true })),
    ...this.category().entries.map((e) => ({ key: e.possessionId!, name: e.name, provider: '', logo: undefined, account: false })),
  ]);

  protected follow(event: Event): void {
    const { open } = event.target as HTMLDetailsElement;
    if (open !== this.open()) this.toggled.emit(open);
  }
}
