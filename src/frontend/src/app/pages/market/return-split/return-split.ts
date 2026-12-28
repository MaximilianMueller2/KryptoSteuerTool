import { Component, computed, input, linkedSignal } from '@angular/core';
import { AssetStory, SplitPeriod } from '../../../core/api/market-api';
import { daySpan } from '../../../core/charts/scales';
import { SPLIT_PERIODS, currencyText, splitBars } from '../story-readings';
import { signedPercent } from '../worlds';

/** „Woher kam die Entwicklung?“: Die Veränderung in Euro, zerlegt in Kurs, Ausschüttungen und Währung. */
@Component({ selector: 'ks-return-split', templateUrl: './return-split.html', styleUrl: './return-split.scss' })
export class ReturnSplitView {
  readonly story = input.required<AssetStory>();

  protected readonly periods = computed(() => this.story().splits.map((s) => ({ id: s.period, label: SPLIT_PERIODS[s.period] })));
  /** Bleibt beim Wechsel des Werts bestehen, solange es den Zeitraum dort gibt. */
  protected readonly period = linkedSignal<{ id: SplitPeriod }[], SplitPeriod>({
    source: this.periods,
    computation: (all, before) => [before?.value, 'year' as const].find((id) => all.some((p) => p.id === id)) ?? all[0]?.id ?? 'year',
  });
  protected readonly split = computed(() => this.story().splits.find((s) => s.period === this.period()) ?? null);
  protected readonly commodity = computed(() => this.story().class === 'Commodities');
  protected readonly view = computed(() => {
    const [s, story] = [this.split(), this.story()];
    if (!s) return null;
    const bars = splitBars(s, this.commodity());
    // Gemeinsamer Maßstab mit der Summe; der Nullpunkt wandert, damit nichts abgeschnitten wird.
    const [low, high] = [Math.min(0, s.total, ...bars.map((b) => b.points)), Math.max(0, s.total, ...bars.map((b) => b.points))];
    const at = (v: number) => ((v - low) / (high - low || 1)) * 100;
    const place = (v: number) => ({ left: Math.min(at(0), at(v)), width: Math.abs(at(v) - at(0)), css: v > 0 ? 'up' : v < 0 ? 'down' : '' });
    return {
      zero: at(0), span: daySpan(s.from, s.to), currency: currencyText(s, story.currency), earnings: s.parts.some((p) => p.id === 'earnings'),
      rows: [...bars.map((b) => ({ ...b, ...place(b.points), sum: false })), { id: 'total', name: 'Zusammen in Euro', text: signedPercent(s.total)!, ...place(s.total), sum: true }],
    };
  });
}
