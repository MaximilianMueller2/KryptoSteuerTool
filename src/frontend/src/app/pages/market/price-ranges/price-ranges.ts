import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { OutlookModel } from '../../../core/api/forecast-api';
import { Amounts, horizonName, longChance, move, usdAmounts } from '../forecast-readings';

/** Spanne an einem Zeitpunkt. `prices`: Kurse, unter denen 10, 25, 50, 75 und 90 % der Verläufe liegen; `up`: Chance auf mehr als heute, `null`, wenn die Rechnung keine Richtung kennt. */
export interface PriceRange { days: number; prices: [number, number, number, number, number]; up: number | null }

export const rangesOf = ({ bands: b, horizons }: OutlookModel): PriceRange[] => horizons.map((h) => ({ days: h.days, prices: [b.p10[h.days], b.p25[h.days], b.p50[h.days], b.p75[h.days], b.p90[h.days]], up: h.upShare }));

const YEARS = ['', '', 'zwei', 'drei', 'vier', 'fünf'];

/** Wo der Kurs zu mehreren Zeitpunkten stehen könnte: je Zeitpunkt ein Balken auf gemeinsamer, logarithmischer Skala. */
@Component({
  selector: 'ks-price-ranges',
  imports: [NgTemplateOutlet],
  templateUrl: './price-ranges.html',
  styleUrl: './price-ranges.scss',
})
export class PriceRanges {
  readonly ranges = input.required<PriceRange[]>();
  readonly price = input.required<number>();
  /** Ohne Angabe US-Dollar. */
  readonly amounts = input<Amounts | null>(null);

  protected readonly directed = computed(() => this.ranges().some((r) => r.up !== null));
  protected readonly names = computed(() => this.amounts() ?? usdAmounts(this.price()));
  /** Bis ein Jahr sofort, der Rest auf Wunsch; jeder Teil hat seine eigene Skala, sonst wären die nahen Spannen kaum zu sehen. */
  protected readonly near = computed(() => this.part(this.ranges().filter((r) => r.days <= 365)));
  protected readonly long = computed(() => this.part(this.ranges().filter((r) => r.days > 365)));
  protected readonly all = computed(() => [...this.near(), ...this.long()]);
  protected readonly longTo = computed(() => YEARS[Math.round(Math.max(0, ...this.ranges().map((r) => r.days)) / 365)]);

  private part(ranges: PriceRange[]) {
    const [now, names] = [this.price(), this.names()];
    const low = Math.log(Math.min(now, ...ranges.map((r) => r.prices[0]))) - 0.05;
    const high = Math.log(Math.max(now, ...ranges.map((r) => r.prices[4]))) + 0.05;
    const at = (v: number) => ((Math.log(v) - low) / (high - low)) * 100;
    return ranges.map(({ days, up, prices: [p10, p25, p50, p75, p90] }) => ({
      name: `in ${horizonName(days)}`, now: at(now), up: up === null ? null : longChance(up),
      wide: { left: at(p10), width: at(p90) - at(p10) }, narrow: { left: at(p25), width: at(p75) - at(p25) }, middle: at(p50),
      likely: names.span(p25, p75), outer: names.span(p10, p90), mid: names.price(p50), move: move(p50, now),
    }));
  }
}
