import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AssetOutlookView } from '../../../core/api/outlook-api';
import { change, factorsOf, swingReading } from '../outlook-readings';

/** Was in der Rechnung steckt, wie es gerade wirkt und was in der Rückrechnung nicht half. */
@Component({ selector: 'ks-outlook-factors', imports: [MatIconModule], templateUrl: './outlook-factors.html', styleUrl: './outlook-factors.scss' })
export class OutlookFactors {
  readonly view = input.required<AssetOutlookView>();
  readonly kind = input.required<'stocks' | 'commodities'>();

  /** Heutige Wirkung je Einfluss, nach seinem Namen. */
  private readonly now = computed<Record<string, string | undefined>>(() => {
    const { growth, pull } = this.view().outlook;
    const swing = swingReading(this.view());
    return {
      'Anstieg aller Aktienmärkte': `${change(growth)} im Jahr`, Schwankung: swing ? `gerade ${swing.name}` : undefined,
      '200-Week MA': pull ? `Preis ${change(pull.distance)} zum Schnitt, das verschiebt die Mitte in einem Jahr um ${change(pull.shift)}` : undefined,
    };
  });
  private readonly all = computed(() => factorsOf(this.kind(), this.view().monthly));
  protected readonly counts = computed(() => this.all().filter((f) => f.counts).map((f) => ({ ...f, now: this.now()[f.name] ?? '' })));
  protected readonly tested = computed(() => this.all().filter((f) => !f.counts));
  protected readonly missing = computed(() => (this.kind() === 'stocks' ? 'Gewinne und Bewertung der Unternehmen (KGV), Zinsen und Konjunktur' : 'Lagerbestände, Förderung und Ernten, Käufe der Zentralbanken und Zinsen'));
}
