import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MarketWorld } from '../../../core/api/market-api';
import { MarketDial } from '../market-dial/market-dial';
import { drivers } from '../market-readings';
import { PERIODS, gaps, headline, signedPercent, worldDef } from '../worlds';

/** Lage eines Markts auf einen Blick: Barometer, Veränderungen, was hilft und was bremst. */
@Component({
  selector: 'ks-world-glance',
  imports: [MarketDial, MatIconModule],
  templateUrl: './world-glance.html',
  styleUrl: './world-glance.scss',
})
export class WorldGlance {
  readonly world = input.required<MarketWorld>();
  readonly refreshing = input(false);

  protected readonly score = computed(() => this.world().score);
  protected readonly def = computed(() => worldDef(this.world().id));
  protected readonly headline = computed(() => headline(this.world()));
  protected readonly gaps = computed(() => (this.refreshing() ? '' : gaps(this.world()).join(', ')));
  protected readonly drivers = computed(() => drivers(this.world().signals));
  protected readonly changes = computed(() => {
    const a = this.world().index;
    return a ? PERIODS.map((p) => ({ name: p.label, value: signedPercent(a[p.id]) ?? '–', css: a[p.id] === null ? '' : a[p.id]! >= 0 ? 'up' : 'down' })) : [];
  });
}
