import { Component, computed, input } from '@angular/core';
import { ForecastView } from '../../../core/api/forecast-api';
import { formatDay, formatNumber } from '../../../core/charts/scales';
import { chance, gain, horizonName, move, roughUsd } from '../forecast-readings';

/** Rückrechnung: Wie gut lagen die Spannen und die Zyklus-Regel früher? */
@Component({
  selector: 'ks-forecast-record',
  templateUrl: './forecast-record.html',
  styleUrl: './forecast-record.scss',
})
export class ForecastRecord {
  readonly view = input.required<ForecastView>();

  protected readonly inside = computed(() =>
    this.view().outlook.models[0].horizons.filter((h) => h.checks > 0).map((h) => ({ name: horizonName(h.days, false), share: h.inside80 * 100, text: chance(h.inside80) })));
  protected readonly turns = computed(() =>
    (this.view().outlook.cycle?.checks ?? []).map((c) => ({
      name: `${c.isTop ? 'Hoch' : 'Tief'} ${c.day.slice(0, 4)}`, open: c.open, day: formatDay(c.day), expected: roughUsd(c.expected), actual: roughUsd(c.actual), off: move(c.actual, c.expected),
    })));
  protected readonly gain = computed(() => {
    const c = this.view().outlook.comparison;
    if (!c) return null;
    const [mix, walk] = [gain(c, 'mix'), gain(c, 'walk')].map((g) => formatNumber(Math.max(0, g) * 100));
    return { mix, walk, year: c.from.slice(0, 4) };
  });
}
