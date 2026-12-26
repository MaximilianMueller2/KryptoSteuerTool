import { Component, computed, input } from '@angular/core';
import { ForecastView } from '../../../core/api/forecast-api';
import { formatUsdShort } from '../../../core/charts/scales';
import { Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { chance, horizonName, levelName, roughUsd } from '../forecast-readings';

const OUTER = 'color-mix(in srgb, var(--ks-c1) 40%, transparent)';
const INNER = 'var(--ks-c1)';

/** Kursspannen der nächsten 365 Tage, dazu Wahrscheinlichkeiten und die Rückrechnung. */
@Component({
  selector: 'ks-price-outlook',
  imports: [ChartCard, TimeChart],
  templateUrl: './price-outlook.html',
  styleUrl: './price-outlook.scss',
})
export class PriceOutlook {
  readonly view = input.required<ForecastView>();

  protected readonly axis = formatUsdShort;
  protected readonly keys = [{ name: '50 % der Verläufe', color: INNER }, { name: '80 % der Verläufe', color: OUTER }];
  protected readonly today = computed(() => this.view().closes.length - 1);
  protected readonly last = computed(() => this.today() + this.view().outlook.bands.p50.length - 1);
  protected readonly choice = computed<Choice>(() => ({ span: { from: Math.max(0, this.today() - 365), to: this.last() } }));
  protected readonly lines = computed(() => [{ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes }]);
  protected readonly events = computed(() => [{ index: this.today(), label: 'heute' }]);
  protected readonly areas = computed(() => {
    const before = Array<null>(this.today()).fill(null);
    const area = (name: string, color: string, lower: number[], upper: number[]) => ({ name, color, lower: [...before, ...lower], upper: [...before, ...upper] });
    const b = this.view().outlook.bands;
    return [area('80 %', OUTER, b.p10, b.p90), area('50 %', INNER, b.p25, b.p75)];
  });
  protected readonly note = computed(() => {
    const b = this.view().outlook.bands;
    return (index: number) => {
      const day = index - this.today();
      return day > 0 ? `80 %: ${roughUsd(b.p10[day])} bis ${roughUsd(b.p90[day])}, 50 %: ${roughUsd(b.p25[day])} bis ${roughUsd(b.p75[day])}` : null;
    };
  });
  protected readonly horizons = computed(() => {
    const { bands: b, horizons } = this.view().outlook;
    return horizons.map((h) => ({
      name: `in ${horizonName(h.days)}`, within: h.days === 365 ? '1 Jahr' : `${h.days} Tage`, wide: `${roughUsd(b.p10[h.days])} bis ${roughUsd(b.p90[h.days])}`, narrow: `${roughUsd(b.p25[h.days])} bis ${roughUsd(b.p75[h.days])}`,
      up: chance(h.upShare), inside80: chance(h.inside80), inside50: chance(h.inside50),
    }));
  });
  protected readonly levels = computed(() => this.view().outlook.levels.map((l) => ({ price: roughUsd(l.price), name: levelName(l), reached: l.reached.map(chance) })));
  protected readonly reading = computed(() => {
    const h = this.horizons()[1];
    return `Schwankt Bitcoin weiter wie in den letzten vier Jahren, liegt der Kurs ${h.name} mit 80\u00a0% Wahrscheinlichkeit zwischen ${h.wide.replace(' bis ', ' und ')}.`;
  });
}
