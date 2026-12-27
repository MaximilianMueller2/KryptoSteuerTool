import { Component, computed, input } from '@angular/core';
import { CoinAspect } from '../../../core/api/coins-api';
import { ASPECTS, scoreWord } from '../coin-readings';

/** Eine Einstufung als kleines Feld: je kräftiger, desto stärker. */
@Component({
  selector: 'ks-score-cell',
  templateUrl: './score-cell.html',
  styleUrl: './score-cell.scss',
})
export class ScoreCell {
  readonly aspect = input.required<CoinAspect>();
  readonly value = input.required<number | null>();
  protected readonly label = computed(() => {
    const [name, v] = [ASPECTS.find((a) => a.id === this.aspect())!.label, this.value()];
    return v === null ? `${name}: offen` : `${name}: ${v} von 5, ${scoreWord(v)}`;
  });
}
