import { Component, computed, input } from '@angular/core';
import { OutlookModel } from '../../../core/api/forecast-api';
import { formatUsdShort } from '../../../core/charts/scales';
import { chance, horizonName, move, roughUsd } from '../forecast-readings';

/** Wo der Kurs zu mehreren Zeitpunkten stehen könnte: je Zeitpunkt ein Balken auf gemeinsamer, logarithmischer Skala. */
@Component({
  selector: 'ks-price-ranges',
  templateUrl: './price-ranges.html',
  styleUrl: './price-ranges.scss',
})
export class PriceRanges {
  readonly model = input.required<OutlookModel>();
  readonly price = input.required<number>();

  private readonly scale = computed(() => {
    const { bands: b, horizons } = this.model();
    const low = Math.log(Math.min(this.price(), ...horizons.map((h) => b.p10[h.days]))) - 0.05;
    const high = Math.log(Math.max(this.price(), ...horizons.map((h) => b.p90[h.days]))) + 0.05;
    return (v: number) => ((Math.log(v) - low) / (high - low)) * 100;
  });
  protected readonly today = computed(() => ({ at: this.scale()(this.price()), text: formatUsdShort(this.price()) }));
  protected readonly rows = computed(() => {
    const { bands: b, horizons } = this.model();
    const at = this.scale();
    const now = this.price();
    return horizons.map((h) => {
      const [p10, p25, p50, p75, p90] = [b.p10, b.p25, b.p50, b.p75, b.p90].map((band) => band[h.days]);
      return {
        name: `in ${horizonName(h.days)}`, up: chance(h.upShare), upWidth: h.upShare * 100,
        wide: { left: at(p10), width: at(p90) - at(p10) }, narrow: { left: at(p25), width: at(p75) - at(p25) }, middle: at(p50),
        low: { price: roughUsd(p10), move: move(p10, now) }, mid: { price: roughUsd(p50), move: move(p50, now) }, high: { price: roughUsd(p90), move: move(p90, now) },
      };
    });
  });
}
