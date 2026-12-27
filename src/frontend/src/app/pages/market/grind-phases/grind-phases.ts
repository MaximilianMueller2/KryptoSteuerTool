import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { GrindSpell, GrindView } from '../../../core/api/forecast-api';
import { daysBetween, formatDay, formatNumber, monthSpan } from '../../../core/charts/scales';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { chance } from '../forecast-readings';

/** So viele Phasen stehen offen da, ältere sind eingeklappt. */
const SHOWN = 5;
/** Ab dieser Dauer sagen Monate mehr als Tage. */
const MONTHS_FROM = 60;

const percent = (change: number): string => `${change < 0 ? '−' : '+'}${formatNumber(Math.abs(change) * 100)}\u00a0%`;
const months = (days: number): string => (days < MONTHS_FROM ? `${days} Tage` : `${formatNumber(days / 30.4)} Monate`);

function median(values: number[]): number {
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.floor(sorted.length / 2)];
}

/** Was der Coin tat, während Bitcoin im Bullenmarkt korrigierte, und wie wahrscheinlich die nächste solche Phase ist. */
@Component({
  selector: 'ks-grind-phases',
  imports: [ChartCard, MatIconModule, NgTemplateOutlet],
  templateUrl: './grind-phases.html',
  styleUrl: './grind-phases.scss',
})
export class GrindPhases {
  readonly grind = input.required<GrindView>();
  readonly name = input.required<string>();

  protected readonly now = computed(() => {
    const { phase, since, fromHigh } = this.grind();
    const below = formatNumber(Math.max(0, -fromHigh) * 100);
    return {
      Correction: { icon: 'hourglass_top', tone: 'bad', title: 'Läuft gerade', about: `Bitcoin korrigiert seit ${formatDay(since)} und steht ${below} % unter seinem Hoch.` },
      Bear: { icon: 'trending_down', tone: 'bad', title: 'Gerade Bärenmarkt', about: `Seit ${formatDay(since)}, Bitcoin steht ${below} % unter seinem Hoch. Zermürbende Phasen gibt es erst im nächsten Anstieg wieder.` },
      Rise: { icon: 'trending_up', tone: 'good', title: 'Gerade keine', about: `Bitcoin steigt seit ${formatDay(since)} und steht ${below} % unter seinem Hoch.` },
    }[phase];
  });

  protected readonly next = computed(() => {
    const n = this.grind().next;
    if (!n) return null;
    const [deep, middle, flat] = n.coin.map((c) => formatNumber(-c * 100));
    const [short, , long] = n.days;
    return { chance: chance(n.chance), share: n.chance, drop: `${middle}\u00a0%`, range: `${flat} bis ${deep}\u00a0%`, days: short < MONTHS_FROM ? `${months(short)} bis ${months(long)}` : `${formatNumber(short / 30.4)} bis ${months(long)}` };
  });

  private readonly rows = computed(() => {
    const past = this.grind().past;
    const deepest = Math.max(0.01, ...past.flatMap((s) => [-s.bitcoin, -s.coin]));
    return [...past].reverse().map((s: GrindSpell) => ({
      key: s.from, when: monthSpan(s.from, s.to), length: `${months(daysBetween(s.from, s.to))}${s.open ? ', läuft noch' : ''}`,
      bitcoin: percent(s.bitcoin), coin: percent(s.coin), bitcoinWidth: (-s.bitcoin / deepest) * 100, coinWidth: (-Math.min(0, s.coin) / deepest) * 100,
      after: s.open ? '' : `Bitcoin wieder am Hoch, ${this.name()} bei ${percent(s.coinAfter)}`, behind: s.coinAfter < 0,
    }));
  });
  protected readonly recent = computed(() => this.rows().slice(0, SHOWN));
  protected readonly older = computed(() => this.rows().slice(SHOWN));

  protected readonly reading = computed(() => {
    const done = this.grind().past.filter((s) => !s.open);
    if (!done.length) return '';
    const behind = done.filter((s) => s.coinAfter < 0).length;
    return `Fiel Bitcoin im Bullenmarkt um ${formatNumber(-median(done.map((s) => s.bitcoin)) * 100)} %, verlor ${this.name()} im Mittel ${formatNumber(-median(done.map((s) => s.coin)) * 100)} %. Stand Bitcoin wieder am Hoch, lag ${this.name()} in ${behind} von ${done.length} Fällen noch darunter.`;
  });
}
