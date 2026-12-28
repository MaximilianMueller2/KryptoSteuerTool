import { Component, computed, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { AssetStory, MarketApi, MarketAsset } from '../../../core/api/market-api';
import { Sparkline } from '../../../core/charts/sparkline/sparkline';
import { formatDay, formatNumber } from '../../../core/charts/scales';
import { AssetProfileView } from '../asset-profile/asset-profile';
import { ReturnSplitView } from '../return-split/return-split';
import { ShareBars } from '../share-bars/share-bars';
import { dividendText, dividendWord, figureTile, stockText, tieWord } from '../story-readings';

interface State { state: 'loading' | 'ready' | 'failed'; story: AssetStory | null }

/** Hintergrund zum gewählten Wert: woher die Entwicklung kam, was darin steckt, wie es der Wirtschaft geht und wie voll die Lager sind. */
@Component({ selector: 'ks-asset-story', imports: [AssetProfileView, ReturnSplitView, ShareBars, Sparkline], templateUrl: './asset-story.html', styleUrl: './asset-story.scss' })
export class AssetStoryView {
  readonly asset = input.required<MarketAsset>();
  private readonly api = inject(MarketApi);

  /** Lädt neu, wenn ein anderer Wert gewählt ist oder es einen neuen Schlusskurs gibt. */
  private readonly loaded = toSignal(toObservable(computed(() => `${this.asset().id}|${this.asset().day}`)).pipe(
    distinctUntilChanged(),
    switchMap((key) => this.api.story(key.split('|')[0]).pipe(map((story): State => ({ state: 'ready', story })), catchError(() => of<State>({ state: 'failed', story: null })), startWith<State>({ state: 'loading', story: null }))),
  ), { initialValue: { state: 'loading', story: null } as State });
  protected readonly state = computed(() => this.loaded().state);
  protected readonly story = computed(() => this.loaded().story);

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
