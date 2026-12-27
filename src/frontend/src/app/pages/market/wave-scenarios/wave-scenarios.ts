import { Component, computed, input, linkedSignal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { ForecastView, ScaleId } from '../../../core/api/forecast-api';
import { daysBetween, formatUsdShort } from '../../../core/charts/scales';
import { ChartArrow, ChartBox, ChartPoint, Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { chance, roughUsd } from '../forecast-readings';
import { SCALES, decisive, openShare, recordReading, scenarioCards, scenarioReading, stepRange } from '../scenario-readings';

const UP = 'var(--ks-high)';
const DOWN = 'var(--ks-low)';
/** So viel länger als der Zeitraum davor darf der gezeigte Rückblick höchstens sein, sonst bliebe für die Pfeile kaum Platz. */
const PAST = 1.3;
/** Seltenere Folgeschritte stehen nur in der Karte. */
const LATER = 0.1;

/** Wohin der Kurs laufen könnte: die Elliott-Zählung bis heute, danach Pfeile mit Chance, Zielbereich und Zeitraum. */
@Component({
  selector: 'ks-wave-scenarios',
  imports: [ChartCard, MatButtonToggleModule, MatIconModule, TimeChart],
  templateUrl: './wave-scenarios.html',
  styleUrl: './wave-scenarios.scss',
})
export class WaveScenarios {
  readonly view = input.required<ForecastView>();

  protected readonly axis = formatUsdShort;
  protected readonly format = roughUsd;
  private readonly all = computed(() => this.view().outlook.scenarios);
  /** Vorgabe sind Monate: lang genug für ein Ziel, kurz genug für frühere Fälle. */
  protected readonly scale = linkedSignal<ScaleId>(() => this.all().find((s) => s.id === 'months')?.id ?? this.all()[0].id);
  protected readonly scales = computed(() => this.all().map((s) => {
    const [first] = scenarioCards(s);
    return { id: s.id, name: SCALES[s.id].name, up: first?.up, chance: first?.chance };
  }));
  protected readonly current = computed(() => this.all().find((s) => s.id === this.scale()) ?? this.all()[0]);
  protected readonly reading = computed(() => scenarioReading(this.current()));
  protected readonly cards = computed(() => scenarioCards(this.current()));
  protected readonly open = computed(() => {
    const share = openShare(this.cards());
    return share < 0.01 ? null : { share, text: chance(share), until: SCALES[this.current().id].until };
  });
  protected readonly record = computed(() => (this.current().record ? recordReading(this.current().record!) : 'Für diesen Zeitraum gibt es zu wenige frühere Fälle, um die Chancen zu prüfen.'));

  protected readonly today = computed(() => this.view().closes.length - 1);
  protected readonly last = computed(() => this.today() + this.current().days);
  protected readonly lines = computed(() => [{ name: this.view().coin.name, color: 'var(--ks-price)', values: this.view().closes }]);
  protected readonly events = computed(() => [{ index: this.today(), label: 'heute' }]);
  protected readonly marks = computed(() => this.current().points.filter((p) => p.label).map((p) => ({ index: this.at(p.day), value: p.price, label: p.label, top: p.isTop })));
  protected readonly choice = linkedSignal<Choice | null>(() => {
    const [first, days] = [this.at(this.current().points[0].day), this.current().days];
    return { span: { from: Math.max(0, first - days * 0.1, this.today() - days * PAST), to: this.last() } };
  });
  protected readonly guides = computed(() => this.cards().slice(0, 1).map((c) => ({ name: c.limit, value: c.scenario.limit, fit: true })));

  /** Das wahrscheinlichste Szenario liegt oben; gemeinsame Schritte erscheinen nur einmal. */
  protected readonly arrows = computed<ChartArrow[]>(() => {
    const arrows = new Map<string, ChartArrow>();
    this.cards().forEach(({ scenario }, rank) => {
      let from: ChartPoint = { index: this.today(), value: this.view().outlook.price };
      scenario.steps.filter((s, i) => i <= decisive(scenario) || s.chance >= LATER).forEach((s, i) => {
        const to = { index: Math.max(from.index + this.current().days * 0.02, this.at(s.middle)), value: Math.sqrt(s.from * s.to) };
        const key = `${s.up}-${s.from}-${s.middle}`;
        if (!arrows.has(key)) arrows.set(key, { key, from, to, color: s.up ? UP : DOWN, dashed: rank > 0 || i > decisive(scenario) });
        from = to;
      });
    });
    return [...arrows.values()].reverse();
  });
  protected readonly boxes = computed<ChartBox[]>(() => this.cards().map(({ scenario }, rank) => {
    const s = scenario.steps[decisive(scenario)];
    const [from, to] = [this.at(s.early), this.at(s.late)];
    return {
      key: `${rank}`, title: chance(s.chance), label: stepRange(s), below: !s.up, color: s.up ? UP : DOWN, soft: rank > 0, low: Math.min(s.from, s.to), high: Math.max(s.from, s.to),
      from, to: Math.min(this.last(), Math.max(to, from + this.current().days * 0.05)),
    };
  }));

  private readonly at = (day: string): number => daysBetween(this.view().start, day);
}
