import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { MarketAsset } from '../../../core/api/market-api';
import { formatDay } from '../../../core/charts/scales';
import { Sparkline } from '../../../core/charts/sparkline/sparkline';
import { ToneScale } from '../tone-scale/tone-scale';
import { signedPercent } from '../worlds';

const TRENDS = { '-1': 'unter Schnitt', '0': 'am Schnitt', '1': 'über Schnitt' } as const;

/** Was in einem Markt steckt, mit Verlauf, Veränderung und Trend. Coins führen zu ihrem Steckbrief. */
@Component({
  selector: 'ks-asset-list',
  imports: [MatIconModule, RouterLink, Sparkline, ToneScale],
  templateUrl: './asset-list.html',
  styleUrl: './asset-list.scss',
})
export class AssetList {
  readonly assets = input.required<MarketAsset[]>();

  protected readonly rows = computed(() => [...this.assets()].sort((a, b) => b.average - a.average).map((a) => ({
    ...a, trend: TRENDS[`${a.tone}`], css: a.tone > 0 ? 'good' : a.tone < 0 ? 'bad' : '', asOf: formatDay(a.day),
    changes: [{ name: '30 Tage', v: a.month }, { name: '1 Jahr', v: a.year }].map((c) => ({ name: c.name, text: signedPercent(c.v) ?? '–', css: c.v === null ? '' : c.v >= 0 ? 'up' : 'down' })),
  })));
}
