import { Component, computed, input, linkedSignal } from '@angular/core';
import { AssetOutlookView, OutlookRange } from '../../../core/api/outlook-api';
import { Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { longChance } from '../../market/forecast-readings';
import { amountsOf, change, isShown, mainHorizon, spanName } from '../outlook-readings';

const OUTER = 'color-mix(in srgb, var(--ks-c1) 40%, transparent)';
const INNER = 'var(--ks-c1)';
const MONTH = 365 / 12;
type Edge = 'low' | 'lowMid' | 'mid' | 'highMid' | 'high';

/** Kurs der letzten Jahre und der Trichter der möglichen Kurse, bis zum letzten verlässlichen Zeitraum. */
@Component({ selector: 'ks-outlook-chart', imports: [ChartCard, TimeChart], templateUrl: './outlook-chart.html', styleUrl: '../../market/price-outlook/price-outlook.scss' })
export class OutlookChart {
  readonly view = input.required<AssetOutlookView>();

  protected readonly keys = [{ name: '50 % der Fälle', color: INNER }, { name: '80 % der Fälle', color: OUTER }];
  private readonly amounts = computed(() => amountsOf(this.view()));
  protected readonly format = computed(() => this.amounts().price);
  /** Letzter Tag mit Kurs; ein Monatsmittel gilt bis zum Ende seines Monats. */
  protected readonly today = computed(() => this.view().days.at(-1)! + (this.view().monthly ? 28 : 0));
  protected readonly last = computed(() => this.today() + this.edge('mid').length - 1);
  /** Selbst gewählter Ausschnitt; neue Kurse setzen ihn nicht zurück, ein anderer Wert schon. */
  protected readonly own = linkedSignal<string, Choice | null>({ source: computed(() => this.view().id), computation: () => null });
  /** Ein kurzer Trichter wäre neben fünf Jahren Kurs kaum zu sehen; dann beginnt der Ausschnitt später. */
  protected readonly choice = computed<Choice>(() => this.own() ?? { span: { from: Math.max(0, this.today() - Math.max(365, 4 * (this.last() - this.today()))), to: this.last() } });
  protected readonly lines = computed(() => {
    const { name, days, closes } = this.view();
    const values = new Array<number>(this.today() + 1);
    days.forEach((day, i) => values.fill(closes[i], day, days[i + 1] ?? values.length));
    return [{ name, color: 'var(--ks-price)', values, width: 1.5 }];
  });
  protected readonly events = computed(() => [{ index: this.today(), label: 'heute' }]);
  protected readonly areas = computed(() => {
    const before = new Array<null>(this.today()).fill(null);
    const area = (name: string, color: string, lower: Edge, upper: Edge) => ({ name, color, lower: [...before, ...this.edge(lower)], upper: [...before, ...this.edge(upper)] });
    return [area('80 %', OUTER, 'low', 'high'), area('50 %', INNER, 'lowMid', 'highMid')];
  });
  protected readonly note = computed(() => {
    const [low, lowMid, highMid, high, names] = [this.edge('low'), this.edge('lowMid'), this.edge('highMid'), this.edge('high'), this.amounts()];
    return (index: number) => {
      const day = index - this.today();
      return day > 0 && day < low.length ? `80 %: ${names.span(low[day], high[day])}\n50 %: ${names.span(lowMid[day], highMid[day])}` : null;
    };
  });
  protected readonly reading = computed(() => {
    const h = mainHorizon(this.view());
    return h ? `In ${spanName(h.months)} am ehesten ${change(h.range.lowMid)} bis ${change(h.range.highMid)}. Chance auf mehr als heute: ${longChance(h.range.up)}.` : '';
  });

  /** Zwischen den gerechneten Zeiträumen wächst eine Spanne mit der Wurzel der Zeit, wie bei zufälligen Schwankungen. */
  private edge(edge: Edge): number[] {
    const points = [{ at: 0, log: 0 }, ...this.view().outlook.horizons.filter(isShown).map((h) => ({ at: Math.round(h.months * MONTH), log: Math.log(1 + (h.range as OutlookRange)[edge]) }))];
    return Array.from({ length: points.at(-1)!.at + 1 }, (_, day) => {
      const next = Math.max(1, points.findIndex((p) => p.at >= day));
      const [a, b] = [points[next - 1], points[next]];
      const share = (Math.sqrt(day) - Math.sqrt(a.at)) / (Math.sqrt(b.at) - Math.sqrt(a.at));
      return this.view().price * Math.exp(a.log + share * (b.log - a.log));
    });
  }
}
