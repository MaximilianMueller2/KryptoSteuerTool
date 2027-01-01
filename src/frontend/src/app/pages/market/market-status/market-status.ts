import { Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { FRED } from '../../../core/api/fred-api';
import { MarketView } from '../../../core/api/market-api';
import { BrokenSources } from '../broken-sources/broken-sources';
import { MarketClass, gapsOf } from '../broken-sources/source-topics';
import { FredAccess } from '../fred-access/fred-access';

/** Hinweise zum Stand der Marktdaten: wird geladen, Quelle gestört, noch nichts da. */
@Component({
  selector: 'ks-market-status',
  imports: [BrokenSources, FredAccess, MatButtonModule, MatIconModule, MatProgressBarModule],
  templateUrl: './market-status.html',
  styleUrl: './market-status.scss',
})
export class MarketStatus {
  readonly view = input.required<MarketView | null>();
  readonly failed = input(false);
  readonly retry = output();

  protected readonly empty = computed(() => this.view()?.signals.length === 0);
  /** Nur auf den Seiten dieser Klasse Störungen nennen, die sie betreffen; ohne Angabe alle. */
  readonly kind = input<MarketClass | null>(null);
  protected readonly gaps = computed(() => gapsOf((this.view()?.sources ?? []).filter((s) => s.id !== 'news' && s.provider !== FRED), this.kind()));
}
