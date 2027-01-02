import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { PageView } from '../../../core/navigation/current-view';
import type { ClassId } from '../../../core/navigation/areas';
import { ActiveSignals } from '../../indicators/active-signals/active-signals';
import { GlanceCards } from '../../indicators/glance-cards/glance-cards';
import { valueGlances } from '../../indicators/value-readings';
import { valueState } from '../../indicators/value-state';
import { cyclePhases, glances } from '../indicator-glance';

/** Alle Bitcoin-Indikatoren auf einen Blick. */
@Component({
  selector: 'ks-indicator-overview',
  imports: [ActiveSignals, GlanceCards, RouterLink],
  templateUrl: './indicator-overview.html',
})
export class IndicatorOverview {
  readonly view = input.required<BitcoinView>();
  /** Die übrigen Ansichten der Seite in ihrer Reihenfolge. */
  readonly views = input.required<readonly PageView[]>();

  /** Schwung und Zeugnis stammen aus derselben Rechnung wie bei allen anderen Coins. */
  protected readonly state = valueState(signal<ClassId>('crypto'), signal('btc'));
  protected readonly phases = computed(() => cyclePhases(this.view()));
  protected readonly groups = computed(() => {
    const v = this.state.view();
    return [...glances(this.view()), ...(v ? valueGlances(v, this.state.records()).filter((g) => g.id === 'momentum' || g.id === 'bilanz') : [])];
  });
}
