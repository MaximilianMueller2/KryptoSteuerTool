import { Component, computed, input } from '@angular/core';
import { formatEur } from '../../../core/charts/scales';
import { Shares, shareText } from './shares-view';

/** Aufteilung des Einkommens als ein Balken mit Beschriftung. */
@Component({ selector: 'ks-shares', templateUrl: './shares.html', styleUrl: './shares.scss' })
export class SharesBar {
  readonly view = input.required<Shares>();
  /** So viele Monate sind gewählt. */
  readonly chosen = input(1);

  protected readonly eur = formatEur;
  protected readonly shareText = shareText;
  protected readonly label = computed(() => this.view().parts.map((p) => `${p.label} ${shareText(p.share)}`).join(', '));
}
