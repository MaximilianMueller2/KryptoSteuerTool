import { Component, computed, inject, input } from '@angular/core';
import { MarketApi, MarketAsset } from '../../../core/api/market-api';
import { Sparkline } from '../../../core/charts/sparkline/sparkline';
import { formatDay, formatNumber } from '../../../core/charts/scales';
import { AssetProfileView } from '../asset-profile/asset-profile';
import { latestOf } from '../latest-of';
import { ReturnSplitView } from '../return-split/return-split';
import { ShareBars } from '../share-bars/share-bars';
import { dividendText, dividendWord, figureTile, stockText, tieWord } from '../story-readings';

/** Hintergrund zum gewählten Wert: woher die Entwicklung kam, was darin steckt, wie es der Wirtschaft geht und wie voll die Lager sind. */
@Component({ selector: 'ks-asset-story', imports: [AssetProfileView, ReturnSplitView, ShareBars, Sparkline], templateUrl: './asset-story.html', styleUrl: './asset-story.scss' })
export class AssetStoryView {
  readonly asset = input.required<MarketAsset>();
  private readonly api = inject(MarketApi);

  private readonly loaded = latestOf(this.asset, (id) => this.api.story(id));
  protected readonly state = computed(() => this.loaded().state);
  protected readonly story = computed(() => this.loaded().data);

  protected readonly figures = computed(() => this.story()?.figures.map(figureTile) ?? []);
  protected readonly stock = computed(() => { const s = this.story(); return s?.stock ? stockText(s.id, s.stock) : null; });
  protected readonly composition = computed(() => {
    const c = this.story()?.composition;
    return c ? { ...c, many: c.count > c.largest.length, day: formatDay(c.day), like: formatNumber(c.effective), topText: formatNumber(c.top), countText: formatNumber(c.count) } : null;
  });
  /** Zwei Einordnungen, die sonst nur in der Tabelle „Vergleich“ stehen. */
  protected readonly facts = computed(() => {
    const s = this.story();
    const word = dividendWord(s?.dividend ?? null);
    return [
      ...(s?.dividend ? [{ id: 'dividend', name: 'Ausschüttungen der letzten 12 Monate', value: dividendText(s.dividend), word: word && `gemessen an früher ${word}` }] : []),
      ...(s?.tie != null ? [{ id: 'tie', name: 'Gleichlauf mit dem Weltmarkt', value: `${formatNumber(Math.max(0, s.tie) * 100)} von 100`, word: tieWord(s.tie) }] : []),
    ];
  });
}
