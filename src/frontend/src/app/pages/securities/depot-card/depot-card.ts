import { Component, computed, input } from '@angular/core';
import { SecurityDepot } from '../../../core/api/securities-api';
import { euros, linesOf, verdict } from '../securities-view';

/** Ein Depot im Jahr: Ergebnis, abgeführte Steuer, ob beides zusammenpasst und woraus es besteht. */
@Component({ selector: 'ks-depot-card', templateUrl: './depot-card.html', styleUrl: './depot-card.scss' })
export class DepotCard {
  readonly depot = input.required<SecurityDepot>();
  /** Zu diesem Depot sind noch Fragen offen. */
  readonly open = input(false);

  protected readonly euros = euros;
  protected readonly paid = computed(() => this.depot().values.taxWithheld - this.depot().values.taxRefunded);
  protected readonly state = computed(() => verdict(this.depot(), this.open()));
  protected readonly lines = computed(() => linesOf(this.depot()));
}
