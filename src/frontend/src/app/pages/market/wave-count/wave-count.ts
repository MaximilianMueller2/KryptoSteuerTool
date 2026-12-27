import { Component, computed, input } from '@angular/core';
import { ForecastView, WaveCount as Wave } from '../../../core/api/forecast-api';
import { daysBetween, formatPercent, formatUsdShort } from '../../../core/charts/scales';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { waveReading, waveRecord } from '../forecast-readings';

/** Eine Elliott-Zählung mit Ziel, Grenze und Trefferquote. */
@Component({
  selector: 'ks-wave-count',
  imports: [TimeChart],
  templateUrl: './wave-count.html',
  styleUrl: './wave-count.scss',
})
export class WaveCount {
  readonly view = input.required<ForecastView>();
  readonly wave = input.required<Wave>();

  protected readonly axis = formatUsdShort;
  protected readonly heading = computed(() => `Bewegungen ab ${formatPercent(this.wave().swing * 100, 0)}`);
  protected readonly reading = computed(() => waveReading(this.wave()));
  protected readonly record = computed(() => waveRecord(this.wave(), Math.max(2013, +this.view().since.slice(0, 4))));
  protected readonly lines = computed(() => [{ name: this.view().coin.name, color: 'var(--ks-price)', values: this.view().closes }]);
  protected readonly marks = computed(() => this.wave().points.map((p) => ({ index: daysBetween(this.view().start, p.day), value: p.price, label: p.label, top: p.isTop })));
  protected readonly first = computed(() => Math.max(0, this.marks()[0].index - 30));
  protected readonly guides = computed(() => [{ name: 'Ziel', value: this.wave().target }, { name: 'Zählung falsch', value: this.wave().limit, end: this.wave().setup !== 'Correction' }]);
  /** Ziel und Grenze sollen auch dann zu sehen sein, wenn der Kurs noch weit davon weg ist. */
  protected readonly domain = computed<[number, number]>(() => {
    const values = [...this.view().closes.slice(this.first()), this.wave().target, this.wave().limit];
    return [Math.min(...values) / 1.1, Math.max(...values) * 1.15];
  });
}
