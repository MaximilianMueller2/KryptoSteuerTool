import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { CoinProfile } from '../../../core/api/coins-api';
import { ASPECTS, scoreWord } from '../coin-readings';

/** Einstufung in sieben Punkten mit Begründung, auf Wunsch neben einem zweiten Coin. */
@Component({
  selector: 'ks-coin-strengths',
  imports: [MatIconModule],
  templateUrl: './coin-strengths.html',
  styleUrl: './coin-strengths.scss',
})
export class CoinStrengths {
  readonly profile = input.required<CoinProfile>();
  readonly other = input<CoinProfile | null>(null);

  protected readonly aspects = ASPECTS;
  protected readonly steps = [1, 2, 3, 4, 5];
  protected readonly rows = computed(() => ASPECTS.map((a) => {
    const other = this.other();
    const coins = [this.profile(), ...(other ? [other] : [])].map((p, i) => {
      const { value, why } = p.scores.find((s) => s.aspect === a.id)!;
      return { symbol: p.symbol, own: i === 0, value, why, word: scoreWord(value), label: `${p.symbol}: ${value === null ? 'offen' : `${value} von 5`}` };
    });
    return { ...a, coins };
  }));
}
