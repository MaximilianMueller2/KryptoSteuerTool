import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, Subscription } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { AI_NAMES, AiProviderId } from '../../../core/api/ai-api';
import { errorMessage } from '../../../core/api/ks-api';
import { MoneyAiApi, MoneyAiInput, MoneyAiView, MoneyAnswer } from '../../../core/api/money-ai-api';
import { followUp } from '../../../core/live/follow-up';
import { poll } from '../../../core/live/poll';
import { AiEnable } from '../../../core/ai/ai-enable/ai-enable';
import { AiStore } from '../../../core/ai/ai-store';

const RUNNING_MS = 3000;
export const LONGEST = 500;

const EXAMPLES = ['Kann ich mir ein Auto für 12.000 € leisten?', 'Wie komme ich schneller auf drei Monate Reserve?', 'Wofür gebe ich auffällig viel aus?'];

/** Groß- und Kleinschreibung, Leerzeichen und Satzzeichen am Ende ändern eine Frage nicht. */
const plain = (question: string) => question.trim().toLowerCase().replace(/\s+/g, ' ').replace(/[?.! ]+$/, '');

/** Eigene Fragen an eine KI. Ein- und ausgeschaltet wird im Fenster „KI“, samt Einwilligung; danach geht nur auf Knopfdruck etwas hinaus. */
@Component({
  selector: 'ks-money-ai',
  imports: [AiEnable, Alert, DatePipe, DecimalPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, NgTemplateOutlet],
  templateUrl: './money-ai.html',
  styleUrl: './money-ai.scss',
})
export class MoneyAi {
  private readonly api = inject(MoneyAiApi);
  protected readonly examples = EXAMPLES;
  protected readonly longest = LONGEST;

  protected readonly view = signal<MoneyAiView | null>(null);
  protected readonly input = signal<MoneyAiInput | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly question = signal('');

  protected readonly nameOf = (id: AiProviderId): string => AI_NAMES[id];
  protected readonly consent = computed(() => this.view()?.consent ?? null);
  /** Einwilligung und Schlüssel gehören zusammen; eins allein genügt nicht. */
  protected readonly on = computed(() => (this.view()?.providers.some((p) => p.hasKey && p.id === this.consent()?.provider) ? this.consent() : null));
  protected readonly latest = computed(() => this.view()?.answers[0] ?? null);
  protected readonly earlier = computed(() => this.view()?.answers.slice(1) ?? []);
  protected readonly ready = computed(() => !!this.input() && !this.busy() && !this.view()?.running && this.question().trim().length >= 5);

  private asked: Subscription | undefined;
  private preview: Subscription | undefined;
  private readonly takeInput = followUp<MoneyAiInput | null>((i) => !!i?.refreshing, () => this.api.input(), (i) => this.input.set(i));

  constructor() {
    inject(AiStore).changed.pipe(takeUntilDestroyed()).subscribe(() => this.load());
    this.load();
    poll(RUNNING_MS, () => (this.view()?.running ? this.api.get() : null), (v) => this.view.set(v));
    inject(DestroyRef).onDestroy(() => [this.asked, this.preview].forEach((s) => s?.unsubscribe()));
  }

  protected load(): void {
    this.asked?.unsubscribe();
    this.asked = this.api.get().subscribe({
      next: (v) => {
        this.view.set(v);
        if (this.on()) this.loadInput();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  private loadInput(): void {
    this.preview?.unsubscribe();
    this.preview = this.api.input().subscribe({ next: this.takeInput, error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected ask(): void {
    const seen = this.input();
    if (!seen || !this.ready()) return;
    const same = this.view()?.answers.find((a) => a.sent === seen.data && plain(a.question) === plain(this.question()));
    if (same && !confirm('Diese Frage hast du mit denselben Zahlen schon gestellt, die Antwort steht auf dieser Seite. Noch einmal zu fragen kann beim Anbieter wieder Geld kosten. Trotzdem senden?')) return;
    this.run(this.api.ask(this.question().trim(), seen.mark), () => this.question.set(''));
  }

  protected remove(answer: MoneyAnswer): void {
    if (confirm('Diese Frage mit ihrer Antwort löschen?')) this.run(this.api.remove(answer.id));
  }

  protected removeAll(): void {
    if (confirm('Alle Fragen und Antworten löschen?')) this.run(this.api.remove());
  }

  private run(action: Observable<unknown>, done?: () => void): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        this.busy.set(false);
        done?.();
        this.load();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
        // Vielleicht haben sich die Zahlen geändert; die Frage bleibt stehen.
        this.load();
      },
    });
  }
}
