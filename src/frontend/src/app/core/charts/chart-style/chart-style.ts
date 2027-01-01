import { Component, Injectable, computed, inject, input, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';

export type PriceStyle = 'line' | 'candles';

const KEY = 'ks-price-style';

/** Linie oder Kerzen: einmal gewählt, gilt es für alle Kurse der App und bleibt im Browser gemerkt. */
@Injectable({ providedIn: 'root' })
export class PriceStyles {
  private readonly chosen = signal<PriceStyle | null>(read());

  /** Ohne eigene Wahl behält jedes Schaubild seine übliche Form. */
  of(usual: PriceStyle): PriceStyle {
    return this.chosen() ?? usual;
  }

  choose(style: PriceStyle): void {
    this.chosen.set(style);
    try {
      localStorage.setItem(KEY, style);
    } catch {
      // Ohne Speicher gilt die Wahl bis zum Neuladen.
    }
  }
}

function read(): PriceStyle | null {
  try {
    const known = localStorage.getItem(KEY);
    return known === 'line' || known === 'candles' ? known : null;
  } catch {
    return null;
  }
}

/** Umschalter zwischen Linie und Kerzen; überall derselbe. */
@Component({ selector: 'ks-chart-style', imports: [MatButtonToggleModule], templateUrl: './chart-style.html', styleUrl: './chart-style.scss' })
export class ChartStyle {
  readonly usual = input<PriceStyle>('line');
  protected readonly styles = inject(PriceStyles);
  protected readonly now = computed(() => this.styles.of(this.usual()));
}
