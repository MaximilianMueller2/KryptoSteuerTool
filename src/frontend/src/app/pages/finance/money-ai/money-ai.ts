import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, Subscription } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { AiProviderId } from '../../../core/api/ai-api';
import { errorMessage } from '../../../core/api/ks-api';
import { MoneyAiApi, MoneyAiInput, MoneyAiView, MoneyAnswer } from '../../../core/api/money-ai-api';
import { followUp } from '../../../core/live/follow-up';
import { poll } from '../../../core/live/poll';
import { AiKey } from '../../../core/ai/ai-key/ai-key';
import { AiStore } from '../../../core/ai/ai-store';

const RUNNING_MS = 3000;
export const LONGEST = 500;

/** Was der Anbieter mit den Daten macht, nach seinen Bedingungen (Stand 29.12.2026). Jährlich prüfen; ändert sich etwas, `MoneyAiService.Terms` erhöhen, dann stimmt der Nutzer neu zu. */
export const PROVIDERS: Record<AiProviderId, { firm: string; keeps: string; url: string }> = {
  claude: {
    firm: 'Anthropic (USA)', url: 'https://privacy.claude.com/en/articles/7996866-how-long-do-you-store-my-organization-s-data',
    keeps: 'Anthropic trainiert damit in der Regel keine Modelle und löscht Fragen und Antworten meist nach 30 Tagen. Länger bleibt, was gegen die Nutzungsregeln verstößt oder was ein Gesetz verlangt.',
  },
  gemini: {
    firm: 'Google (USA)', url: 'https://ai.google.dev/gemini-api/terms',
    keeps: 'Für Nutzer in der EU verbessert Google damit nach eigenen Angaben keine Produkte, auch nicht bei kostenlosen Schlüsseln. Google speichert Fragen und Antworten eine begrenzte Zeit, um Missbrauch zu erkennen; wie lange, steht dort nicht.',
  },
};

const EXAMPLES = ['Kann ich mir ein Auto für 12.000 € leisten?', 'Wie komme ich schneller auf drei Monate Reserve?', 'Wofür gebe ich auffällig viel aus?'];

/** Groß- und Kleinschreibung, Leerzeichen und Satzzeichen am Ende ändern eine Frage nicht. */
const plain = (question: string) => question.trim().toLowerCase().replace(/\s+/g, ' ').replace(/[?.! ]+$/, '');

/** Eigene Fragen an eine KI. Ausgeschaltet, bis der Nutzer ausdrücklich einwilligt; danach geht nur auf Knopfdruck etwas hinaus. */
@Component({
  selector: 'ks-money-ai',
  imports: [Alert, AiKey, DatePipe, DecimalPipe, FormsModule, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, NgTemplateOutlet],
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

  /** Formular der Einwilligung. Nichts darin ist vorbelegt. */
  protected readonly deciding = signal(false);
  protected readonly picked = signal<AiProviderId | null>(null);
  protected readonly agreed = signal(false);

  protected readonly consent = computed(() => this.view()?.consent ?? null);
  protected readonly provider = computed(() => this.view()?.providers.find((p) => p.id === this.consent()?.provider) ?? null);
  protected readonly choice = computed(() => {
    const id = this.picked();
    return id ? { ...PROVIDERS[id], name: this.nameOf(id) } : null;
  });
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

  protected nameOf(id: AiProviderId): string {
    return this.view()?.providers.find((p) => p.id === id)?.name ?? id;
  }

  protected load(): void {
    this.asked?.unsubscribe();
    this.asked = this.api.get().subscribe({
      next: (v) => {
        this.view.set(v);
        if (v.consent && !this.deciding()) this.loadInput();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  private loadInput(): void {
    this.preview?.unsubscribe();
    this.preview = this.api.input().subscribe({ next: this.takeInput, error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  /** Öffnet das Formular, immer ohne Häkchen: Auch eine Änderung ist eine neue Entscheidung. */
  protected decide(): void {
    this.picked.set(null);
    this.agreed.set(false);
    this.error.set(null);
    this.deciding.set(true);
    this.loadInput();
  }

  protected cancel(): void {
    this.deciding.set(false);
    if (this.consent()) this.loadInput();
  }

  protected pick(id: AiProviderId): void {
    this.picked.set(id);
    this.agreed.set(false);
  }

  protected agree(): void {
    const [id, view] = [this.picked(), this.view()];
    if (id && view && this.agreed()) this.run(this.api.agree(id, view.terms), () => this.deciding.set(false));
  }

  protected revoke(): void {
    if (confirm('Einwilligung widerrufen? Danach sendet die App nichts mehr. Was schon gesendet wurde, kann sie nicht zurückholen. Deine Antworten hier bleiben, bis du sie löschst.')) this.run(this.api.revoke(), () => this.input.set(null));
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
