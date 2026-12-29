import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { HintsView } from '../../../core/api/finance-api';
import { euros, monthOf } from '../../finance/budget/budget-view';
import { hintText } from '../../finance/hints/hint-view';
import { Tile } from '../tile/tile';

/** Was im Monat frei ist und was gerade wichtig ist; ohne Bankkonto der Weg dorthin. */
@Component({ selector: 'ks-finance-tile', imports: [MatButtonModule, MatIconModule, RouterLink, Tile], templateUrl: './finance-tile.html', styleUrl: './finance-tile.scss' })
export class FinanceTile {
  readonly view = input.required<HintsView>();

  protected readonly euros = euros;
  protected readonly monthOf = monthOf;
  protected readonly hints = computed(() => this.view().hints.map((h) => ({ id: h.id, ...hintText(h) })));
}
