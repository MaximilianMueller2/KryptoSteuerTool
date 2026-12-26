import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Holding } from '../../../core/api/models';

/** Bestand laut Buchungen mit Kaufpreis, ungefährem heutigem Wert und dem Tag, ab dem der Verkauf steuerfrei ist. */
@Component({
  selector: 'ks-holdings-table',
  imports: [DecimalPipe],
  templateUrl: './holdings-table.html',
  styleUrl: './holdings-table.scss',
})
export class HoldingsTable {
  readonly holdings = input.required<Holding[]>();
  /** Aktuelle Euro-Kurse je Coin; `null`, solange keine da sind. */
  readonly prices = input<Record<string, number> | null>(null);

  protected readonly hasPrices = computed(() => this.prices() !== null);

  /** Ungefährer Wert zum aktuellen Kurs; ohne Kurs kein Wert statt 0. */
  protected valueOf(h: Holding): number | null {
    const price = this.prices()?.[h.asset.toUpperCase()];
    return price ? price * h.quantity : null;
  }

  /** Ab wann ein Verkauf steuerfrei ist; bei mehreren Käufen gilt das Datum nur für den ältesten Teil. */
  protected freeText(h: Holding): string {
    const from = new Date(h.nextTaxFreeFrom);
    const date = from.toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' });
    if (from.getTime() <= Date.now()) return h.lots === 1 ? 'jetzt' : 'ein Teil schon jetzt';
    return h.lots === 1 ? `ab ${date}` : `ein Teil ab ${date}`;
  }
}
