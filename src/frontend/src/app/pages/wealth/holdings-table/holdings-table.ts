import { Component, computed, input } from '@angular/core';
import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Holding } from '../../../core/api/models';
import { holdingGroups, isRest } from './holding-groups';

/** Bestand laut Buchungen je Coin: heutiger Wert, Kaufpreis und als Balken der Teil, der schon steuerfrei wäre. Aufgeklappt je Konto. */
@Component({
  selector: 'ks-holdings-table',
  imports: [DecimalPipe, NgTemplateOutlet, RouterLink, MatButtonModule, MatIconModule],
  templateUrl: './holdings-table.html',
  styleUrl: './holdings-table.scss',
})
export class HoldingsTable {
  readonly holdings = input.required<Holding[]>();
  /** Aktuelle Euro-Kurse je Coin; `null`, solange keine da sind. */
  readonly prices = input<Record<string, number> | null>(null);

  protected readonly hasPrices = computed(() => this.prices() !== null);
  protected readonly groups = computed(() => holdingGroups(this.holdings(), this.prices()));
  protected readonly main = computed(() => this.groups().filter((g) => !isRest(g)));
  protected readonly rest = computed(() => this.groups().filter(isRest));
  protected readonly firstOpen = computed(() => this.groups().find((g) => g.open) ?? null);

  /** Ab wann ein Verkauf steuerfrei ist; bei mehreren Käufen gilt das Datum nur für den ältesten Teil. */
  protected freeText(h: Holding): string {
    if (h.open) return 'Punkte offen';
    if (h.quantity === 0) return 'nichts mehr da';
    const from = new Date(h.nextTaxFreeFrom);
    const date = from.toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' });
    if (from.getTime() <= Date.now()) return h.lots === 1 || h.taxFreeQuantity >= h.quantity ? 'steuerfrei' : 'ein Teil steuerfrei';
    return h.lots === 1 ? `ab ${date}` : `ein Teil ab ${date}`;
  }
}
