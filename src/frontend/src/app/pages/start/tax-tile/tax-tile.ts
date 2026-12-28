import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { FilingListItem } from '../../../core/api/models';
import { formatEur } from '../../../core/charts/scales';
import { TaxStep } from '../../tax-overview/tax-steps';
import { Tile } from '../tile/tile';

/** Stand der Steuer für ein Jahr: die drei Schritte, der nächste als Knopf und das Ergebnis, sobald es eines gibt. */
@Component({ selector: 'ks-tax-tile', imports: [MatButtonModule, MatIconModule, RouterLink, Tile], templateUrl: './tax-tile.html', styleUrl: './tax-tile.scss' })
export class TaxTile {
  readonly year = input.required<number>();
  readonly steps = input.required<TaxStep[]>();
  readonly filings = input<FilingListItem[]>([]);

  protected readonly next = computed(() => this.steps().find((s) => !s.done) ?? null);
  /** Aus dem neuesten Report des Jahres; ein Entwurf kann sich noch ändern. */
  protected readonly result = computed(() => {
    const f = this.filings().filter((x) => x.year === this.year()).sort((a, b) => b.createdAtUtc.localeCompare(a.createdAtUtc))[0];
    if (!f) return null;
    const rows = [
      { name: 'Verkauf von Coins', value: f.section23TaxableEur }, { name: 'Staking, Lending', value: f.section22TaxableEur }, { name: 'Futures', value: f.futuresNetEur },
    ].filter((r) => r.value !== 0);
    return { draft: f.isDraft || f.dataChanged, rows: rows.map((r) => ({ name: r.name, value: formatEur(r.value) })) };
  });
}
