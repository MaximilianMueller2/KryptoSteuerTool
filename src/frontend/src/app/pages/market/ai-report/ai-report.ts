import { DatePipe } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AiAnalysis } from '../../../core/api/ai-api';
import { formatNumber, formatUsd } from '../../../core/charts/scales';
import { DIRECTIONS, outcomeText } from '../ai-readings';
import { TONES } from '../market-readings';

/** Eine gespeicherte Analyse der KI: Lage, drei Szenarien neben der reinen Kursstatistik, Einflüsse und Quellen. */
@Component({
  selector: 'ks-ai-report',
  imports: [DatePipe, MatButtonModule, MatIconModule],
  templateUrl: './ai-report.html',
  styleUrl: './ai-report.scss',
})
export class AiReport {
  readonly analysis = input.required<AiAnalysis>();
  readonly removed = output<void>();

  protected readonly scenarios = computed(() => this.analysis().report.scenarios.map((s) => ({
    ...s, ...DIRECTIONS[s.direction], base: formatNumber(this.analysis().base[s.direction] * 100), happened: this.analysis().outcome?.direction === s.direction,
  })));
  protected readonly drivers = computed(() => this.analysis().report.drivers.map((d) => ({ ...d, ...TONES[d.effect] })));
  protected readonly outcome = computed(() => outcomeText(this.analysis()));
  protected readonly price = computed(() => formatUsd(this.analysis().price));
  protected readonly cost = computed(() => formatUsd(this.analysis().costUsd));

  protected host(url: string): string {
    return new URL(url).hostname.replace(/^www\./, '');
  }
}
