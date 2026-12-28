import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MarketWorld } from '../../../core/api/market-api';
import { SignalList } from '../signal-list/signal-list';
import { ToneScale } from '../tone-scale/tone-scale';
import { driverWord } from '../story-readings';

/** „Was treibt?“: vier Bereiche als Skala. Aufgeklappt stehen die Kennzahlen dahinter. */
@Component({ selector: 'ks-world-drivers', imports: [MatIconModule, SignalList, ToneScale], templateUrl: './world-drivers.html', styleUrl: './world-drivers.scss' })
export class WorldDrivers {
  readonly world = input.required<MarketWorld>();
  protected readonly rows = computed(() => {
    const { drivers, signals } = this.world();
    return drivers.map((d) => ({ ...d, word: driverWord(d), missing: d.missing.join(', '), signals: d.signals.map((id) => signals.find((s) => s.id === id)).filter((s) => !!s) }));
  });
}
