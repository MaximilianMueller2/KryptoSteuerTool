import { Component, input } from '@angular/core';

/** Erklärt die englischen Wörter der Marktseiten dort, wo sie stehen: Wer neu ist, soll sie nicht nachschlagen müssen. */
@Component({ selector: 'ks-market-words', templateUrl: './market-words.html', styleUrl: './market-words.scss' })
export class MarketWords {
  /** Auch die Gruppen der Coins erklären. */
  readonly coins = input(false);
}
