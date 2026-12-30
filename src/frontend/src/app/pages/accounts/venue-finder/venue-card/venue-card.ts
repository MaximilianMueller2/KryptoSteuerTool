import { Component, computed, input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { knownProvider } from '../../account-catalog';
import { ProviderLogo } from '../../provider-logo/provider-logo';
import { Cost, Criterion, Ranked } from '../venue-rating';

/** „2,50 €“; bei Krypto und Aktien steht beides da, ein unbekannter Aufschlag dahinter. */
export function costText(cost: Cost, currency: string): string {
  const money = (v: number) => new Intl.NumberFormat('de-DE', { style: 'currency', currency, currencyDisplay: currency === 'CHF' ? 'code' : 'symbol' }).format(v);
  const both = cost.crypto !== null && cost.stocks !== null;
  const crypto = cost.crypto === null ? '' : `${money(cost.crypto)}${both ? ' Krypto' : ''}${cost.open ? ' + Kursaufschlag' : ''}`;
  return [crypto, cost.stocks === null ? '' : `${money(cost.stocks)}${both ? ' Aktien' : ''}`].filter((t) => !!t).join(' · ');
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
  readonly currency = input.required<string>();
  /** Art der Darstellung; `other` klappt zu. */
  readonly kind = input.required<'best' | 'reserve' | 'other'>();

  protected readonly venue = computed(() => this.ranked().venue);
  protected readonly logo = computed(() => knownProvider(this.venue().name)?.logo);
  protected readonly cost = computed(() => costText(this.ranked().cost, this.currency()));
  protected readonly steps = [1, 2, 3];

  protected levelText(c: Criterion): string {
    return c.word ?? (c.level === null ? 'nicht belegt' : ['schwach', 'mittel', 'gut'][c.level - 1]);
  }
}
