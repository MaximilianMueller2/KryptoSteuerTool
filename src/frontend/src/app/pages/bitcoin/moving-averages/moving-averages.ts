import { Component, computed, inject, input } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { maDays, maName, movingAverage } from '../../../core/charts/averages';
import { Overlay } from '../../../core/charts/cycle-overlay/cycle-overlay';
import { MA_COLORS, MaPicker } from '../../../core/charts/ma-picker/ma-picker';
import { MaSettings } from '../../../core/charts/ma-settings';
import { formatPercent, formatUsdShort } from '../../../core/charts/scales';
import { ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { START_DAYS, above, averagesReading } from '../bitcoin-readings';
import { ChartCard } from '../chart-card/chart-card';

/** Kurs mit frei wählbaren Moving Averages. */
@Component({
  selector: 'ks-moving-averages',
  imports: [ChartCard, MaPicker, TimeChart],
  templateUrl: './moving-averages.html',
  styleUrl: './moving-averages.scss',
})
export class MovingAverages {
  readonly view = input.required<BitcoinView>();
  private readonly settings = inject(MaSettings);

  protected readonly axis = formatUsdShort;
  protected readonly days = START_DAYS;
  private readonly averages = computed(() => this.settings.list().map((s, i) => ({ name: maName(s), color: MA_COLORS[i], values: movingAverage(this.view().closes, s), days: maDays(s) })));
  protected readonly lines = computed<ChartLine[]>(() => [{ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes, width: 1.5 }, ...this.averages()]);
  protected readonly reading = computed(() => averagesReading(this.view(), this.averages()));
  /** Übereinander liegt der Abstand zur Linie, die 200 Tagen am nächsten kommt. */
  protected readonly overlay = computed<Overlay | null>(() => {
    const [line] = [...this.averages()].sort((a, b) => Math.abs(a.days - 200) - Math.abs(b.days - 200));
    return line ? { name: `Abstand zum ${line.name}`, values: above(this.view(), line.values), start: this.view().start!, marks: this.view(), format: (v) => formatPercent(v, 0), guides: [{ name: 'auf dem MA', value: 0 }] } : null;
  });
}
