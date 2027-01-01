import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AssetOutlookView } from '../../../core/api/outlook-api';
import { FactorMap } from '../../market/factor-map/factor-map';
import { OIL_STOCKS, change, factorsOf, swingReading } from '../outlook-readings';

/** Was in der Rechnung steckt, wie es gerade wirkt und was in der Rückrechnung nicht half. */
@Component({ selector: 'ks-outlook-factors', imports: [FactorMap, MatIconModule], templateUrl: './outlook-factors.html', styleUrl: './outlook-factors.scss' })
export class OutlookFactors {
  readonly view = input.required<AssetOutlookView>();
  readonly kind = input.required<'stocks' | 'commodities'>();

  /** Heutige Wirkung je Einfluss, nach seinem Namen. */
  private readonly now = computed<Record<string, string | undefined>>(() => {
    const { growth, pull, stocks } = this.view().outlook;
    const swing = swingReading(this.view());
    return {
      'Anstieg aller Aktienmärkte': `${change(growth)} im Jahr`, Schwankung: swing ? `gerade ${swing.name}` : undefined,
      '200-Week MA': pull ? `Preis ${change(pull.distance)} zum Schnitt, das verschiebt die Mitte in einem Jahr um ${change(pull.shift)}` : undefined,
      [OIL_STOCKS]: stocks ? `gerade ${stocks.percent > 5 ? 'voll' : stocks.percent < -5 ? 'knapp' : 'üblich gefüllt'} (${change(stocks.percent / 100)} zur Jahreszeit), das verschiebt die Mitte in sechs Monaten um ${change(stocks.shift)}` : 'gerade kein aktueller Stand, deshalb ohne Wirkung',
    };
  });
  private readonly all = computed(() => factorsOf(this.kind(), this.view().monthly, this.view().id));
  protected readonly counts = computed(() => this.all().filter((f) => f.counts).map((f) => ({ ...f, now: this.now()[f.name] ?? '' })));
  protected readonly tested = computed(() => this.all().filter((f) => !f.counts));
}
