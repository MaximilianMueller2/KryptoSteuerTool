import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { HintsView } from '../../../core/api/finance-api';
import { euros, monthOf } from '../../finance/budget/budget-view';
import { hintText } from '../../finance/hints/hint-view';
import { percentOf, wordOf } from '../../finance/saving-rate/saving-view';
import { Tile } from '../tile/tile';

/** Was im Monat frei ist und was gerade wichtig ist; ohne Bankkonto der Weg dorthin. */
@Component({ selector: 'ks-finance-tile', imports: [MatButtonModule, MatIconModule, RouterLink, Tile], templateUrl: './finance-tile.html', styleUrl: './finance-tile.scss' })
export class FinanceTile {
  readonly view = input.required<HintsView>();

  protected readonly euros = euros;
  protected readonly monthOf = monthOf;
  protected readonly saving = computed(() => {
    const s = this.view().saving;
    if (!s?.level || s.rate === null || !s.target) return null;
    const word = wordOf(s.level, true).word;
    return { word: word.charAt(0).toLowerCase() + word.slice(1), text: `Im ${monthOf(s.month).split(' ')[0]} voraussichtlich ${percentOf(s.rate)}, vereinbart ${percentOf(s.target / s.income)}.` };
  });
  protected readonly hints = computed(() => this.view().hints.map((h) => ({ id: h.id, ...hintText(h) })));
}
