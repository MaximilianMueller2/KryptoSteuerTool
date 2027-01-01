import { Component, computed, input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { knownProvider } from '../../account-catalog';
import { ProviderLogo } from '../../provider-logo/provider-logo';
import { Cost, Criterion, Ranked, Wishes, examplesOf, moneyText, ratesOf } from '../venue-rating';
import { Home } from '../venues';

/** „2,50 €“; bei Krypto und Aktien steht beides da. Ein unbekannter Aufschlag steht beim Prozentsatz. */
export function costText(cost: Cost, home: Home): string {
  const both = cost.crypto !== null && cost.stocks !== null;
  return [cost.crypto === null ? '' : `${moneyText(cost.crypto, home)}${both ? ' Krypto' : ''}`, cost.stocks === null ? '' : `${moneyText(cost.stocks, home)}${both ? ' Aktien' : ''}`].filter((t) => !!t).join(' · ');
}

/** Ein Anbieter: groß an erster Stelle, sonst als Zeile zum Aufklappen. */
@Component({
  selector: 'ks-venue-card',
  imports: [NgTemplateOutlet, RouterLink, MatButtonModule, MatIconModule, ProviderLogo],
  templateUrl: './venue-card.html',
  styleUrl: './venue-card.scss',
})
export class VenueCard {
  readonly ranked = input.required<Ranked>();
  readonly wishes = input.required<Wishes>();
  /** Art der Darstellung; `other` klappt zu. */
  readonly kind = input.required<'best' | 'reserve' | 'other'>();

  protected readonly venue = computed(() => this.ranked().venue);
  protected readonly logo = computed(() => knownProvider(this.venue().name)?.logo);
  protected readonly cost = computed(() => costText(this.ranked().cost, this.wishes().home));
  protected readonly amount = computed(() => this.money(this.wishes().amount));
  protected readonly rates = computed(() => ratesOf(this.venue(), this.wishes()));
  protected readonly examples = computed(() => {
    const { home, amount } = this.wishes();
    return examplesOf(this.venue(), this.wishes()).map((e) => ({ amount: this.money(e.amount), own: e.amount === amount, crypto: e.cost.crypto === null ? null : moneyText(e.cost.crypto, home), stocks: e.cost.stocks === null ? null : moneyText(e.cost.stocks, home) }));
  });
  protected readonly steps = [1, 2, 3];

  private money(value: number): string {
    return `${value.toLocaleString('de-DE', { maximumFractionDigits: 2 })} ${this.wishes().home === 'CH' ? 'CHF' : '€'}`;
  }

  protected levelText(c: Criterion): string {
    return c.word ?? (c.level === null ? 'nicht belegt' : ['schwach', 'mittel', 'gut'][c.level - 1]);
  }
}
