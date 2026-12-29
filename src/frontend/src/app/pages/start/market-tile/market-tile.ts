import { Component, computed, inject, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { BitcoinApi, BitcoinPrice } from '../../../core/api/bitcoin-api';
import { ForecastApi, ForecastView } from '../../../core/api/forecast-api';
import { MarketWorld } from '../../../core/api/market-api';
import { formatPrice } from '../../../core/charts/scales';
import { LIVE_MS } from '../../../core/live/live-prices';
import { poll } from '../../../core/live/poll';
import { remembered } from '../../../core/live/remembered';
import { longChance, roughUsd } from '../../market/forecast-readings';
import { TONES, verdict } from '../../market/market-readings';
import { signedPercent, worldDef } from '../../market/worlds';
import { MarketWords } from '../../../core/navigation/market-words/market-words';
import { Tile } from '../tile/tile';

/** Der Markt auf einen Blick: Bitcoin jetzt und in einem Jahr, dazu die Lage der fünf Märkte. */
@Component({ selector: 'ks-market-tile', imports: [MarketWords, MatIconModule, RouterLink, Tile], templateUrl: './market-tile.html', styleUrl: './market-tile.scss' })
export class MarketTile {
  readonly worlds = input<MarketWorld[]>([]);
  private readonly price = remembered<BitcoinPrice>('btc-price');
  private readonly forecast = remembered<ForecastView>('btc-forecast');

  protected readonly bitcoin = computed(() => {
    const p = this.price();
    return p && { usd: formatPrice(p.usd), change: signedPercent(p.change24h), up: (p.change24h ?? 0) >= 0 };
  });
  /** Der Weltmarkt neben Bitcoin, damit beides mit einem Blick zu vergleichen ist. */
  protected readonly stocks = computed(() => {
    const world = this.worlds().find((w) => w.id === 'stocks')?.index;
    return world?.month == null ? null : { month: signedPercent(world.month), year: signedPercent(world.year), up: world.month >= 0, yearUp: (world.year ?? 0) >= 0 };
  });
  /** Dieselbe Rechnung, die auch die Prognose zuerst zeigt. */
  protected readonly ahead = computed(() => {
    const v = this.forecast();
    const model = v?.ai?.model ?? v?.outlook.models[0];
    const year = model?.horizons.find((h) => h.days === 365);
    return year ? { chance: longChance(year.upShare), share: year.upShare * 100, middle: roughUsd(model!.bands.p50[365]) } : null;
  });
  protected readonly marks = computed(() => this.worlds().map((w) => {
    const v = w.score === null ? null : verdict(w.score);
    return { ...worldDef(w.id), word: v?.word ?? 'keine Daten', tone: v?.tone ?? 'none', mark: v ? TONES[v.tone].icon : 'more_horiz' };
  }));

  constructor() {
    const bitcoin = inject(BitcoinApi);
    const take = (p: BitcoinPrice | null) => { if (p) this.price.set(p); };
    bitcoin.price().subscribe({ next: take, error: () => undefined });
    poll(LIVE_MS, () => bitcoin.price(), take);
    inject(ForecastApi).view('BTC').subscribe({ next: (f) => this.forecast.set(f), error: () => undefined });
  }
}
