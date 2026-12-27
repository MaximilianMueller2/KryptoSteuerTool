import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MarketWorld } from '../../../core/api/market-api';
import { Period, ranking, signedPercent } from '../worlds';

const PERIODS: { id: Period; label: string }[] = [{ id: 'month', label: '30 Tage' }, { id: 'quarter', label: '90 Tage' }, { id: 'year', label: '1 Jahr' }];

/** Was lief am besten? Balken um die Nulllinie, die besten oben. */
@Component({
  selector: 'ks-market-bars',
  imports: [RouterLink],
  templateUrl: './market-bars.html',
  styleUrl: './market-bars.scss',
})
export class MarketBars {
  readonly worlds = input.required<MarketWorld[]>();

  protected readonly periods = PERIODS;
  protected readonly period = signal<Period>('quarter');
  protected readonly rows = computed(() => {
    const bars = ranking(this.worlds(), this.period());
    const [low, high] = [Math.min(0, ...bars.map((b) => b.value)), Math.max(0, ...bars.map((b) => b.value))];
    const at = (v: number) => ((v - low) / (high - low || 1)) * 100;
    return bars.map((b) => ({ ...b, text: signedPercent(b.value)!, up: b.value >= 0, zero: at(0), left: Math.min(at(0), at(b.value)), width: Math.abs(at(b.value) - at(0)) }));
  });
}
