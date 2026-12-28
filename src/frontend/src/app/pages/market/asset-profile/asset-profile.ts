import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AssetProfile } from '../../../core/api/market-api';
import { formatDay } from '../../../core/charts/scales';

/** Steckbrief: was der Wert ist, was ihn stützt und drückt und was gerade zählt. */
@Component({ selector: 'ks-asset-profile', imports: [MatIconModule], templateUrl: './asset-profile.html', styleUrl: './asset-profile.scss' })
export class AssetProfileView {
  readonly profile = input.required<AssetProfile>();
  readonly name = input.required<string>();
  protected readonly asOf = computed(() => formatDay(this.profile().asOf));
}
