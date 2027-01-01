import { Component, Injectable, computed, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

export type PriceStyle = 'line' | 'candles';

const KEY = 'ks-price-styles';

/** Linie oder Kerzen, für jede Karte einzeln gewählt und im Browser gemerkt. */
@Injectable({ providedIn: 'root' })
export class PriceStyles {
  private readonly chosen = signal<Readonly<Record<string, PriceStyle>>>(read());

  /** @param card Name der Karte; ohne eigene Wahl behält sie ihre übliche Form. */
  of(card: string, usual: PriceStyle = 'line'): PriceStyle {
    return this.chosen()[card] ?? usual;
  }

  choose(card: string, style: PriceStyle): void {
    this.chosen.update((c) => ({ ...c, [card]: style }));
    try {
      localStorage.setItem(KEY, JSON.stringify(this.chosen()));
    } catch {
      // Ohne Speicher gilt die Wahl bis zum Neuladen.
    }
  }
}

function read(): Record<string, PriceStyle> {
  try {
    const known: unknown = JSON.parse(localStorage.getItem(KEY) ?? '{}');
    return Object.fromEntries(Object.entries(known ?? {}).filter(([, v]) => v === 'line' || v === 'candles'));
  } catch {
    return {};
  }
}

/** Zwei kleine Zeichen oben rechts in einer Karte: Linie oder Kerzen. Überall dieselben. */
@Component({ selector: 'ks-chart-style', imports: [MatIconModule], templateUrl: './chart-style.html', styleUrl: './chart-style.scss' })
export class ChartStyle {
  /** Name der Karte, deren Schaubild umgeschaltet wird. */
  readonly card = input.required<string>();
  readonly usual = input<PriceStyle>('line');
  protected readonly styles = inject(PriceStyles);
  protected readonly now = computed(() => this.styles.of(this.card(), this.usual()));
}
