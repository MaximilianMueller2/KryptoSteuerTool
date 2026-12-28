import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { CheckQuestion, NumbersState } from '../../../core/api/equities-api';
import { ToneScale } from '../../market/tone-scale/tone-scale';
import { QUESTIONS, answerOf, readingOf } from '../equity-readings';

/** Eine der fünf Fragen: Antwort in einem Wort, Skala, wichtigster Beleg; alle Messwerte zum Aufklappen. */
@Component({
  selector: 'ks-check-row',
  imports: [MatIconModule, ToneScale],
  templateUrl: './check-row.html',
  styleUrl: './check-row.scss',
})
export class CheckRow {
  readonly question = input.required<CheckQuestion>();
  readonly state = input.required<NumbersState>();
  /** Währung des Berichts. */
  readonly currency = input('USD');

  protected readonly about = computed(() => QUESTIONS[this.question().id]);
  protected readonly answer = computed(() => answerOf(this.question(), this.state()));
  protected readonly readings = computed(() => this.question().readings.map((r) => readingOf(r, this.currency())).filter((r) => r !== null));
  protected readonly position = computed(() => (this.question().position ?? 50) / 50 - 1);
  protected readonly tone = computed(() => {
    const p = this.question().position;
    return p === null ? '' : p < 100 / 3 ? 'low' : p < 200 / 3 ? 'mid' : 'high';
  });
}
