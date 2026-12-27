import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { OutlookHorizon, OutlookModel } from '../../../core/api/forecast-api';
import { formatUsdShort } from '../../../core/charts/scales';
import { horizonName, longChance, move, priceSpan, roughUsd } from '../forecast-readings';

/** Wo der Kurs zu mehreren Zeitpunkten stehen könnte: je Zeitpunkt ein Balken auf gemeinsamer, logarithmischer Skala. */
@Component({
  selector: 'ks-price-ranges',
  imports: [NgTemplateOutlet],
  templateUrl: './price-ranges.html',
  styleUrl: './price-ranges.scss',
})
export class PriceRanges {
  readonly model = input.required<OutlookModel>();
  readonly price = input.required<number>();

  /** Bis ein Jahr sofort, der Rest auf Wunsch; jeder Teil hat seine eigene Skala, sonst wären die nahen Spannen kaum zu sehen. */
  protected readonly near = computed(() => this.part(this.model().horizons.filter((h) => h.days <= 365)));
  protected readonly long = computed(() => this.part(this.model().horizons.filter((h) => h.days > 365)));
  protected readonly all = computed(() => [...this.near(), ...this.long()]);
  protected readonly today = computed(() => formatUsdShort(this.price()));

  private part(horizons: OutlookHorizon[]) {
    const b = this.model().bands;
    const now = this.price();
    const low = Math.log(Math.min(now, ...horizons.map((h) => b.p10[h.days]))) - 0.05;
    const high = Math.log(Math.max(now, ...horizons.map((h) => b.p90[h.days]))) + 0.05;
    const at = (v: number) => ((Math.log(v) - low) / (high - low)) * 100;
    return horizons.map((h) => {
      const [p10, p25, p50, p75, p90] = [b.p10, b.p25, b.p50, b.p75, b.p90].map((band) => band[h.days]);
      return {
        name: `in ${horizonName(h.days)}`, now: at(now), up: longChance(h.upShare), upWidth: h.upShare * 100,
        wide: { left: at(p10), width: at(p90) - at(p10) }, narrow: { left: at(p25), width: at(p75) - at(p25) }, middle: at(p50),
        likely: priceSpan(p25, p75), outer: priceSpan(p10, p90), mid: roughUsd(p50), move: move(p50, now),
      };
    });
  }
}
