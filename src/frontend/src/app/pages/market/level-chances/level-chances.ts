import { Component, computed, input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { OutlookModel } from '../../../core/api/forecast-api';
import { chance, horizonName, move, roughUsd } from '../forecast-readings';

/** Chance, dass ein Kurs bis zu einem Zeitpunkt mindestens einmal erreicht wird; je kräftiger das Feld, desto wahrscheinlicher. */
@Component({
  selector: 'ks-level-chances',
  imports: [NgTemplateOutlet],
  templateUrl: './level-chances.html',
  styleUrl: './level-chances.scss',
})
export class LevelChances {
  readonly model = input.required<OutlookModel>();
  readonly price = input.required<number>();

  protected readonly horizons = computed(() => this.model().horizons.map((h) => ({ name: horizonName(h.days, false), short: h.days < 365 ? `${h.days} T` : `${Math.round(h.days / 365)} J` })));
  private readonly rows = computed(() =>
    this.model().levels.map((l) => ({
      up: l.factor > 1, price: roughUsd(l.price), name: l.isHigh ? 'All-Time High' : move(l.price, this.price()),
      cells: l.reached.map((share) => ({ text: chance(share).replace('unter ', '< ').replace('über ', '> '), fill: Math.round(share * 85) })),
    })),
  );
  protected readonly above = computed(() => this.rows().filter((r) => r.up));
  protected readonly below = computed(() => this.rows().filter((r) => !r.up));
  protected readonly now = computed(() => roughUsd(this.price()));
}
