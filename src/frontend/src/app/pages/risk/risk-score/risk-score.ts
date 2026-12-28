import { DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { CrashResult, WarningScore } from '../../../core/api/risk-api';
import { Segments } from '../../../core/charts/segments/segments';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { AREAS, percent, stepLine } from '../risk-readings';
import { RiskSigns } from '../risk-signs/risk-signs';
import { WARNING, trendText, warningLimits } from '../warning-readings';

/** Frühwarn-Score von 0 bis 100: Stufe, acht Bereiche mit allen Zeichen und was früher in jeder Stufe folgte. */
@Component({
  selector: 'ks-risk-score',
  imports: [DecimalPipe, MatIconModule, RiskSigns, RouterLink, Segments, TimeChart],
  templateUrl: './risk-score.html',
  styleUrl: './risk-score.scss',
})
export class RiskScore {
  readonly app = input.required<CrashResult>();
  readonly warning = input.required<WarningScore>();

  protected readonly level = computed(() => WARNING[this.warning().level]);
  protected readonly trend = computed(() => trendText(this.warning()));
  protected readonly limits = computed(() => warningLimits(this.warning()));
  protected readonly together = computed(() => this.warning().combos.filter((c) => c.active).map((c) => c.name).join('; '));
  /** Bereiche mit den meisten Warnungen zuerst. */
  protected readonly areas = computed(() => {
    const signs = [...this.app().signs, ...this.app().context];
    return this.warning().areas.map((a) => ({ ...a, ...AREAS[a.id], share: a.known ? a.active / a.known : -1, signs: signs.filter((s) => s.area === a.id).sort((x, y) => Number(y.active) - Number(x.active)) })).sort((x, y) => y.share - x.share);
  });
  protected readonly steps = computed(() => {
    const top = Math.max(...this.warning().steps.map((s) => s.share ?? 0), 0.01);
    return this.warning().steps.map((s, i, all) => ({
      ...s, ...WARNING[s.level], now: s.level === this.warning().level, range: i === 0 ? `unter ${s.to}` : i === all.length - 1 ? `ab ${s.from}` : `${s.from} bis ${s.to}`, width: ((s.share ?? 0) / top) * 100,
      text: s.share === null ? 'kam nie vor' : percent(s.share), cases: `${s.months} Monate, ${s.followed} von ${s.phases} Phasen`,
    }));
  });

  protected readonly format = (v: number): string => String(Math.round(v));
  protected readonly lines = computed(() => stepLine('Frühwarn-Score', this.warning().history));
  protected readonly first = computed(() => this.warning().history.days[0] ?? 0);
  protected readonly guides = computed(() => this.warning().steps.slice(1).map((s) => ({ name: WARNING[s.level].word, value: s.from, soft: true })));
}
