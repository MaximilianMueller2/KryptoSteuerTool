import { Component, computed, input, model } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { PriceUnit, formatNumber, priceIn } from '../../../core/charts/scales';
import { Theory, theoryReading } from '../chart-theories';

/** Mögliche Fortsetzungen als Karten; ein Klick zeigt nur diese im Schaubild. */
@Component({
  selector: 'ks-theory-list',
  imports: [MatIconModule],
  templateUrl: './theory-list.html',
  styleUrl: './theory-list.scss',
})
export class TheoryList {
  readonly theories = input.required<Theory[]>();
  readonly price = input.required<number>();
  readonly unit = input<PriceUnit>('usd');
  /** Schlüssel der gewählten Theorie. */
  readonly selected = model<string | null>(null);

  protected readonly cards = computed(() => this.theories().map((t, i) => {
    const formatPrice = priceIn(this.unit());
    const change = t.target === null ? null : (t.target / this.price() - 1) * 100;
    return {
      t, number: i + 1, ...theoryReading(t, this.unit()), target: t.target === null ? '' : formatPrice(t.target), stop: t.stop === null ? '' : `${t.up ? 'unter' : 'über'} ${formatPrice(t.stop)}`,
      change: change === null ? '' : `${change >= 0 ? '+' : '−'}${formatNumber(Math.abs(change), 1)}\u00a0%`,
    };
  }));

  protected toggle(key: string): void {
    this.selected.set(this.selected() === key ? null : key);
  }
}
