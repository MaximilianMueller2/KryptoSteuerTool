import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { Chapter, Situation, Step, answerOf, isOpen, shortAnswer } from '../../questions';

/** Alle Fragen mit ihrer Antwort auf einen Blick; ein Klick führt zurück zur Frage. */
@Component({
  selector: 'ks-question-list',
  imports: [MatIconModule],
  templateUrl: './question-list.html',
  styleUrl: './question-list.scss',
})
export class QuestionList {
  readonly steps = input.required<Step[]>();
  readonly situation = input.required<Situation>();
  readonly picked = output<string>();

  protected readonly chapters = computed(() => {
    const groups = new Map<Chapter, { id: string; short: string; text: string; icon: string; open: boolean }[]>();
    for (const { chapter, question: q } of this.steps()) {
      const open = isOpen(q, this.situation());
      const icon = !open ? 'check_circle' : answerOf(q, this.situation()) === 'later' ? 'schedule' : answerOf(q, this.situation()) === 'carried' ? 'history' : 'radio_button_unchecked';
      groups.set(chapter, [...(groups.get(chapter) ?? []), { id: q.id, short: q.short, text: shortAnswer(q, this.situation()), icon, open }]);
    }
    return [...groups].map(([chapter, rows]) => ({ title: chapter.title, icon: chapter.icon, rows, done: rows.filter((r) => !r.open).length }));
  });
}
