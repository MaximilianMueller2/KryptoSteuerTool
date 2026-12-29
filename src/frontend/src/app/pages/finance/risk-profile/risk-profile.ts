import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { InvestingView, MixLevel, RiskAnswers } from '../../../core/api/finance-api';
import { monthOf } from '../budget/budget-view';
import { LEVELS, QUESTIONS, conductTexts, levelOf, limitText, pastText, percent } from '../investing/investing-view';

/** Fünf Fragen, daraus eine Stufe; sie lässt sich jederzeit selbst wählen. */
@Component({ selector: 'ks-risk-profile', imports: [MatButtonModule, MatIconModule], templateUrl: './risk-profile.html', styleUrl: './risk-profile.scss' })
export class RiskProfile {
  readonly view = input.required<InvestingView>();
  readonly busy = input(false);
  readonly answered = output<RiskAnswers | null>();
  readonly chosen = output<MixLevel | null>();

  protected readonly questions = QUESTIONS;
  protected readonly levels = LEVELS;
  protected readonly percent = percent;
  protected readonly monthOf = monthOf;

  // Eigene Eingaben; nur wirklich andere Antworten des Servers ersetzen sie.
  private readonly known = computed(() => this.view().profile.answers, { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) });
  protected readonly draft = linkedSignal<Partial<RiskAnswers>>(() => this.known() ?? {});
  protected readonly editing = signal(false);
  protected readonly complete = computed(() => QUESTIONS.every((q) => this.draft()[q.key]));

  protected readonly level = computed(() => {
    const { level, suggested, own, limits } = this.view().profile;
    if (!level) return null;
    const past = this.view().mixes?.mixes.find((m) => m.level === level);
    return { ...levelOf(level), past: past ? pastText(past) : null, why: own && suggested && own !== suggested ? `Selbst gewählt. Aus deinen Antworten ergäbe sich „${levelOf(suggested).label}“.` : own ? 'Selbst gewählt.' : limitText(limits) };
  });
  protected readonly conduct = computed(() => conductTexts(this.view().conduct));
  protected readonly table = computed(() => this.view().mixes?.mixes.map((m) => ({ ...m, label: levelOf(m.level).label })) ?? []);

  protected answer(key: keyof RiskAnswers, id: string): void {
    this.draft.update((d) => ({ ...d, [key]: id }));
  }

  protected save(): void {
    if (this.busy() || !this.complete()) return;
    this.answered.emit(this.draft() as RiskAnswers);
    this.editing.set(false);
  }

  /** Wer die vorgeschlagene Stufe antippt, folgt wieder den Antworten. */
  protected choose(id: MixLevel): void {
    this.chosen.emit(id === this.view().profile.suggested ? null : id);
  }
}
