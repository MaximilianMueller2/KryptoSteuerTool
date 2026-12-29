import { Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { FRED } from '../../../core/api/fred-api';
import { MarketView } from '../../../core/api/market-api';
import { BrokenSources } from '../broken-sources/broken-sources';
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
  protected readonly broken = computed(() => (this.view()?.refreshing ? [] : [...new Set((this.view()?.sources ?? []).filter((s) => s.error && s.id !== 'news' && s.provider !== FRED).map((s) => s.provider))]));
}
