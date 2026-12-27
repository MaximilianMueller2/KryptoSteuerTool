import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { PageView, VIEW_PARAM } from '../../../core/navigation/current-view';
import { cyclePhases, glances } from '../indicator-glance';

const ARROWS = { up: 'arrow_upward', down: 'arrow_downward', flat: 'remove' };

/** Alle Indikatoren auf einen Blick: je Ansicht eine Karte, die zu den Schaubildern führt. */
@Component({
  selector: 'ks-indicator-overview',
  imports: [MatIconModule, RouterLink],
  templateUrl: './indicator-overview.html',
  styleUrl: './indicator-overview.scss',
})
export class IndicatorOverview {
  readonly view = input.required<BitcoinView>();
  /** Die übrigen Ansichten der Seite in ihrer Reihenfolge. */
  readonly views = input.required<readonly PageView[]>();

  protected readonly arrows = ARROWS;
  protected readonly phases = computed(() => cyclePhases(this.view()));
  protected readonly cards = computed(() => {
    const groups = glances(this.view());
    return this.views().map((v) => ({ ...v, params: { [VIEW_PARAM]: v.id }, rows: groups.find((g) => g.id === v.id)?.rows ?? [] }));
  });
}
