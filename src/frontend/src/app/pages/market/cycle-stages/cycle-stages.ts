import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { CycleStage, ForecastView } from '../../../core/api/forecast-api';
import { formatDay, formatMonth } from '../../../core/charts/scales';
import { chance, horizonName, move, roughUsd } from '../forecast-readings';

const word = (isTop: boolean) => (isTop ? 'Hoch' : 'Tief');

/** Die nächsten Wendepunkte des Vierjahreszyklus als Karten: der gerade gesuchte und die danach, bei Bitcoin zwei, bei anderen Coins einer. */
@Component({
  selector: 'ks-cycle-stages',
  imports: [MatIconModule],
  templateUrl: './cycle-stages.html',
  styleUrl: './cycle-stages.scss',
})
export class CycleStages {
  readonly view = input.required<ForecastView>();

  protected readonly follows = computed(() => this.view().coin.symbol !== 'BTC');
  private readonly cycle = computed(() => this.view().outlook.cycle!);

  protected readonly current = computed(() => {
    const c = this.cycle().current;
    return {
      title: `${word(c.isTop)} dieses Zyklus`, top: c.isTop, price: roughUsd(c.price), day: formatDay(c.day), beaten: c.isTop ? 'überboten' : 'unterboten',
      share: c.holds.mix, mix: chance(c.holds.mix), cycle: chance(c.holds.cycle), walk: chance(c.holds.walk),
      ahead: c.ahead ? `${roughUsd(c.ahead.p10)} bis ${roughUsd(c.ahead.p90)}` : null,
    };
  });

  protected readonly next = computed(() => {
    const price = this.view().outlook.price;
    const [first, second] = this.cycle().next;
    const card = (s: CycleStage, title: string, from: number, since: string) => ({
      title, top: s.isTop, price: roughUsd(s.p50), move: `${move(s.p50, from)} ${since}`, range: `${roughUsd(s.p10)} bis ${roughUsd(s.p90)}`, when: `${formatMonth(s.from)} bis ${formatMonth(s.to)}`,
    });
    return [...(first ? [card(first, `Nächstes ${word(first.isTop)}`, price, 'gegenüber heute')] : []), ...(second ? [card(second, `${word(second.isTop)} danach`, first.p50, `nach dem ${word(first.isTop)}`)] : [])];
  });

  /** Chance auf ein neues Allzeithoch im längsten Zeitraum. */
  protected readonly newHigh = computed(() => {
    const mix = this.view().outlook.models[0];
    const high = mix.levels.find((l) => l.isHigh);
    return high && high.reached.length ? { share: chance(high.reached[high.reached.length - 1]), within: horizonName(mix.horizons[mix.horizons.length - 1].days), price: roughUsd(high.price) } : null;
  });
}
