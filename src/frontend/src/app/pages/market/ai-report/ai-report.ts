import { DatePipe } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AiAnalysis } from '../../../core/api/ai-api';
import { formatDay, formatNumber, formatUsd } from '../../../core/charts/scales';
import { AiRanges } from '../ai-ranges/ai-ranges';
import { DIRECTIONS, TOPICS, VERDICTS, outcomeText } from '../ai-readings';
import { zoneName } from '../forecast-readings';
import { TONES } from '../market-readings';

/** Eine gespeicherte Analyse der KI: zuerst, was sie an der Rechnung der App ändert, dann Szenarien, Einflüsse und Quellen. */
@Component({
  selector: 'ks-ai-report',
  imports: [AiRanges, DatePipe, MatButtonModule, MatIconModule],
  templateUrl: './ai-report.html',
  styleUrl: './ai-report.scss',
})
export class AiReport {
  readonly analysis = input.required<AiAnalysis>();
  readonly removed = output<void>();

  protected readonly scenarios = computed(() => this.analysis().report.scenarios.map((s) => ({
    ...s, ...DIRECTIONS[s.direction], base: formatNumber((this.analysis().base?.[s.direction] ?? 0) * 100), happened: this.analysis().outcome?.direction === s.direction,
  })));
  protected readonly drivers = computed(() => this.analysis().report.drivers.map((d) => ({ ...d, ...TONES[d.effect] })));
  /** Was wirkt, steht vor dem Neutralen; ohne Beleg bleibt nur der Name. */
  protected readonly factors = computed(() => (this.analysis().report.factors ?? []).flatMap((f) => (f.effect === 'unknown' ? [] : [{ ...f, ...TONES[f.effect], effect: f.effect, name: TOPICS[f.topic], lasts: f.term === 'long' ? 'wirkt über Monate' : 'wirkt einige Wochen' }]))
    .sort((a, b) => Number(a.effect === 'neutral') - Number(b.effect === 'neutral')));
  protected readonly unknown = computed(() => (this.analysis().report.factors ?? []).filter((f) => f.effect === 'unknown').map((f) => TOPICS[f.topic]).join(', '));
  protected readonly coins = computed(() => (this.analysis().report.coins ?? []).map((c) => ({ ...c, ...TONES[c.effect] })));
  protected readonly moves = computed(() => (this.analysis().report.moves ?? []).map((m) => ({ ...m, day: formatDay(m.day) })));
  protected readonly noise = computed(() => this.analysis().report.noise ?? []);
  protected readonly signals = computed(() => (this.analysis().report.signals ?? []).map((s) => ({ ...s, title: s.name, ...VERDICTS[s.verdict] })));
  protected readonly zones = computed(() => (this.analysis().report.zones ?? []).map((z) => ({ name: zoneName(z.low, z.high), reason: z.reason })));
  protected readonly outcome = computed(() => outcomeText(this.analysis()));
  /** Nur Bitcoin wird in Dollar geprüft, alles andere in Veränderungen. */
  protected readonly price = computed(() => (this.analysis().kind === 'crypto' ? formatUsd(this.analysis().price) : null));
  protected readonly usage = computed(() => {
    const { costUsd, usage } = this.analysis();
    if (costUsd !== null) return `Verbrauch laut Preisliste: etwa ${formatUsd(costUsd)}`;
    return usage ? `Verbrauch: ${formatNumber(usage.input)} Token gelesen${usage.cached ? `, davon ${formatNumber(usage.cached)} verbilligt aus dem Zwischenspeicher` : ''}, ${formatNumber(usage.output)} geschrieben. Was das kostet, steht in deinem Google-Konto.` : '';
  });
  protected readonly searches = computed(() => this.analysis().queries.map((text) => ({ text, url: `https://www.google.com/search?q=${encodeURIComponent(text)}` })));

  protected host(url: string): string {
    return new URL(url).hostname.replace(/^www\./, '');
  }
}
