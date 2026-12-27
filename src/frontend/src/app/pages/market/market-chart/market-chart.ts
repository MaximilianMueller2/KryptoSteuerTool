import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MarketView } from '../../../core/api/market-api';
import { daysBetween } from '../../../core/charts/scales';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { ChartDef, recessions } from '../market-charts';

/** Ein Schaubild des Markt-Bereichs nach seiner Beschreibung in `market-charts.ts`. */
@Component({
  selector: 'ks-market-chart',
  imports: [ChartCard, MatIconModule, TimeChart],
  templateUrl: './market-chart.html',
  styleUrl: './market-chart.scss',
})
export class MarketChart {
  readonly view = input.required<MarketView>();
  readonly def = input.required<ChartDef>();

  protected readonly lines = computed(() => this.def().lines(this.view()).filter((l) => l.values.some((v) => v !== null)));
  protected readonly first = computed(() => Math.max(0, daysBetween(this.view().start, this.def().from ?? this.view().start)));
  protected readonly events = computed(() => (this.def().recessions ? recessions(this.view()) : []));
  protected readonly overlay = computed(() => {
    const [first] = this.lines();
    const { cycles, format, axis, guides, domain, log } = this.def();
    return !first || cycles === false ? null : { name: first.name, values: first.values as (number | null)[], start: this.view().start, marks: this.view(), format, axis, guides, domain, log };
  });
  protected readonly source = computed(() => this.view().sources.find((s) => s.id === this.def().source));
}
