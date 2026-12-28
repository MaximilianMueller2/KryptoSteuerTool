import { Component, computed, input, linkedSignal } from '@angular/core';
import { ForecastView, OutlookModel } from '../../../core/api/forecast-api';
import { daysBetween, formatUsdShort } from '../../../core/charts/scales';
import { ChartMark, Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { rangeReading, roughUsd } from '../forecast-readings';

const OUTER = 'color-mix(in srgb, var(--ks-c1) 40%, transparent)';
const INNER = 'var(--ks-c1)';

/** Bisheriger Kurs und mögliche Spannen bis über das übernächste Tief hinaus, mit Hochs, Tiefs und Halvings. */
@Component({
  selector: 'ks-price-outlook',
  imports: [ChartCard, TimeChart],
  templateUrl: './price-outlook.html',
  styleUrl: './price-outlook.scss',
})
export class PriceOutlook {
  readonly view = input.required<ForecastView>();
  readonly model = input.required<OutlookModel>();

  protected readonly axis = formatUsdShort;
  protected readonly keys = [{ name: '50 % der Verläufe', color: INNER }, { name: '80 % der Verläufe', color: OUTER }];
  protected readonly today = computed(() => this.view().closes.length - 1);
  protected readonly last = computed(() => this.today() + this.model().bands.p50.length - 1);
  /** Selbst gewählter Ausschnitt; neue Kurse setzen ihn nicht zurück, ein anderer Coin schon. */
  protected readonly own = linkedSignal<string, Choice | null>({ source: computed(() => this.view().coin.symbol), computation: () => null });
  protected readonly choice = computed<Choice>(() => this.own() ?? { span: { from: 0, to: this.last() } });
  protected readonly lines = computed(() => [{ name: this.view().coin.name, color: 'var(--ks-price)', values: this.view().closes }]);
  protected readonly events = computed(() => {
    const halvings = this.view().halvings.map((day) => ({ index: this.at(day), label: 'Halving' })).filter((e) => e.index > 0 && e.index < this.last());
    return [...halvings, { index: this.today(), label: 'heute' }];
  });
  /** Frühere Hochs und Tiefs; ohne Zyklus fehlen die erwarteten, weil diese Rechnung keine kennt. */
  protected readonly marks = computed<ChartMark[]>(() => {
    const cycle = this.view().outlook.cycle;
    if (!cycle) return [];
    const past = cycle.checks.map((c) => ({ index: this.at(c.day), value: c.actual, label: `${c.isTop ? 'Hoch' : 'Tief'} ${c.day.slice(0, 4)}`, top: c.isTop }));
    const ahead = this.model().id === 'walk' ? [] : cycle.next.map((s) => ({ index: this.at(s.middle), value: s.p50, label: `${s.isTop ? 'Hoch' : 'Tief'} um ${s.middle.slice(0, 4)}?`, top: s.isTop }));
    return [...past, ...ahead].filter((m) => m.index >= 0);
  });
  protected readonly areas = computed(() => {
    const before = Array<null>(this.today()).fill(null);
    const area = (name: string, color: string, lower: number[], upper: number[]) => ({ name, color, lower: [...before, ...lower], upper: [...before, ...upper] });
    const b = this.model().bands;
    return [area('80 %', OUTER, b.p10, b.p90), area('50 %', INNER, b.p25, b.p75)];
  });
  protected readonly note = computed(() => {
    const b = this.model().bands;
    return (index: number) => {
      const day = index - this.today();
      return day > 0 ? `80 %: ${roughUsd(b.p10[day])} bis ${roughUsd(b.p90[day])}\n50 %: ${roughUsd(b.p25[day])} bis ${roughUsd(b.p75[day])}` : null;
    };
  });
  protected readonly reading = computed(() => {
    const { bands: b, horizons } = this.model();
    const year = horizons.find((h) => h.days === 365)!;
    return rangeReading(year, [b.p25[year.days], b.p75[year.days]]);
  });

  private readonly at = (day: string): number => daysBetween(this.view().start, day);
}
