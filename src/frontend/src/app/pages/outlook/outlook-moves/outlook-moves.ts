import { Component, computed, input } from '@angular/core';
import { AssetOutlookView } from '../../../core/api/outlook-api';
import { chance } from '../../market/forecast-readings';
import { isShown, spanName } from '../outlook-readings';

/** Chance auf eine deutliche Bewegung nach oben oder unten je Zeitraum. */
@Component({ selector: 'ks-outlook-moves', templateUrl: './outlook-moves.html', styleUrl: './outlook-moves.scss' })
export class OutlookMoves {
  readonly view = input.required<AssetOutlookView>();

  protected readonly rows = computed(() => this.view().outlook.horizons.filter(isShown).map(({ months, range: r }) => ({
    name: `in ${spanName(months)}`, fall: chance(r.fall), between: chance(1 - r.fall - r.rise), rise: chance(r.rise), widths: [r.fall, 1 - r.fall - r.rise, r.rise].map((s) => s * 100),
  })));
}
