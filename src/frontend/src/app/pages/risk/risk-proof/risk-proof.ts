import { Component, computed, input } from '@angular/core';
import { CrashResult } from '../../../core/api/risk-api';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { crashRow, limits, percent } from '../risk-readings';

const DAY_MS = 86_400_000;

/** Womit die Zahl belegt ist: Abstürze je Anzahl der Zeichen, der frühere Stand des Tachos und jeder Absturz seit 1961. */
@Component({ selector: 'ks-risk-proof', imports: [TimeChart], templateUrl: './risk-proof.html', styleUrl: './risk-proof.scss' })
export class RiskProof {
  readonly app = input.required<CrashResult>();

  protected readonly limits = computed(() => limits(this.app()));
  protected readonly steps = computed(() => {
    const { steps, active } = this.app();
    const top = Math.max(...steps.map((s) => s.share ?? 0), 0.01);
    return steps.map((s) => ({
      ...s, now: s.count === active, name: s.count === 1 ? '1 Zeichen' : `${s.count} Zeichen`, width: ((s.share ?? 0) / top) * 100, text: s.share === null ? 'kam nie vor' : percent(s.share),
      cases: s.months === 0 ? '' : `${s.months} Monate in ${s.phases === 1 ? 'einer Phase' : `${s.phases} Phasen`}`,
    }));
  });
  protected readonly crashes = computed(() => this.app().crashes.map((c) => crashRow(c, this.app().signs.length)));

  protected readonly format = (v: number): string => percent(v);
  protected readonly start = computed(() => this.app().history.start);
  protected readonly lines = computed(() => {
    const { days, chances } = this.app().history;
    if (!days.length) return [];
    const values = new Array<number | null>(days.at(-1)! + 28).fill(null);
    days.forEach((d, i) => values.fill(chances[i], d, days[i + 1] ?? values.length));
    return [{ name: 'Stand des Tachos', color: 'var(--ks-c1)', values, width: 1.5, step: true }];
  });
  protected readonly bands = computed(() => {
    const at = (day: string) => Math.round((Date.parse(day) - Date.parse(this.start())) / DAY_MS);
    return this.app().crashes.map((c) => ({ name: 'Absturz', color: 'var(--ks-low)', from: at(c.peak), to: at(c.trough) }));
  });
  protected readonly guides = computed(() => [{ name: 'üblich', value: this.app().usual, soft: true }]);
  protected readonly first = computed(() => this.app().history.days[0] ?? 0);
}
