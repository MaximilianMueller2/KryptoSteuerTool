import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, effect, inject, input, model, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { Observable, Subscription, of, switchMap } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { AiAnalysis, AiApi, AiInput, AiModel, AiProviderId, AiRenewal, AiTarget, AiView } from '../../../core/api/ai-api';
import { AiBlend } from '../../../core/api/forecast-api';
import { errorMessage } from '../../../core/api/ks-api';
import { AiKey } from '../../../core/ai/ai-key/ai-key';
import { payAgain } from '../../../core/ai/pay-again';
import { AiStore, removeQuestion } from '../../../core/ai/ai-store';
import { AiStatus } from '../ai-status/ai-status';
import { AiReport } from '../ai-report/ai-report';
import { recordText } from '../ai-readings';

/** So oft fragt die Seite nach, solange eine Analyse läuft. */
const POLL_MS = 5_000;

const RENEWALS: { id: AiRenewal; name: string }[] = [
  { id: 'Off', name: 'Nur auf Knopfdruck' },
  { id: 'Stale', name: 'Sobald die letzte überholt ist' },
  { id: 'Daily', name: 'Täglich' },
];

/** KI als Ergänzung der Prognose: prüft und korrigiert die Rechnung der App. Läuft auf Knopfdruck, auf Wunsch auch regelmäßig, und zeigt vorher, was gesendet wird. */
@Component({
  selector: 'ks-ai-forecast',
  imports: [Alert, AiKey, AiReport, AiStatus, DatePipe, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, RouterLink],
  templateUrl: './ai-forecast.html',
  styleUrl: './ai-forecast.scss',
})
export class AiForecast implements OnInit {
  private readonly api = inject(AiApi);
  private readonly keys = inject(AiStore);
  /** Aktienmarkt, Rohstoff oder Aktie; ohne Angabe Bitcoin. Für einen anderen Wert wird der Kasten neu angelegt. */
  readonly target = input<AiTarget | null>(null);
  /** Ob die jüngste Analyse noch in der Prognose steckt. */
  readonly blend = input<AiBlend | null>(null);
  /** Die Prognose steht; vorher erneuert die KI nichts von selbst. */
  readonly ready = input(false);
  /** Eine Analyse kam hinzu oder wurde gelöscht. */
  readonly changed = output();
  /** Analyse und Einstellungen aufgeklappt; zugeklappt steht nur da, was die KI gerade beiträgt. */
  readonly open = model(false);
  protected readonly renewals = RENEWALS;

  private readonly destroyRef = inject(DestroyRef);
  private timer: ReturnType<typeof setTimeout> | undefined;
  private asked: Subscription | undefined;

  protected readonly view = signal<AiView | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly input = signal<AiInput | null>(null);
  protected readonly posts = signal(true);
  protected readonly models = signal<AiModel[]>([]);
  protected readonly chosen = signal('');

  private readonly picked = signal<AiProviderId | null>(null);
  /** Gewählt, sonst zuletzt benutzt, sonst der erste mit Schlüssel. */
  protected readonly provider = computed(() => {
    const v = this.view()!;
    const byId = (id: AiProviderId | null | undefined) => v.providers.find((p) => p.id === id);
    const last = byId(v.analyses[0]?.provider);
    return byId(this.picked()) ?? (last?.hasKey ? last : undefined) ?? v.providers.find((p) => p.hasKey) ?? v.providers[0];
  });
  protected readonly connected = computed(() => this.view()!.providers.some((p) => p.hasKey));
  protected readonly latest = computed(() => this.view()?.analyses[0] ?? null);
  protected readonly older = computed(() => this.view()?.analyses.slice(1) ?? []);
  protected readonly records = computed(() => (this.view()?.records ?? []).map((r) => recordText(this.view()!.providers.find((p) => p.id === r.provider)?.name ?? r.provider, r)));

  protected readonly many = computed(() => ({ crypto: 'Coins', stocks: 'Aktienmärkte', commodities: 'Rohstoffe', equities: 'Aktien' })[this.target()!.kind]);
  /** Eine einzelne Firma statt eines ganzen Markts. */
  protected readonly company = computed(() => this.target()?.kind === 'equities');

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
    // Einmal je Besuch; ob eine Analyse erlaubt und fällig ist, entscheidet das Backend.
    const renewal = effect(() => {
      if (!this.ready()) return;
      renewal.destroy();
      untracked(() => this.api.renew(this.target()).subscribe({ next: ({ started }) => started && this.load(), error: () => undefined }));
    });
  }

  ngOnInit(): void {
    this.keys.changed.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.load());
    this.load();
  }

  protected load(): void {
    clearTimeout(this.timer);
    this.asked?.unsubscribe();
    this.asked = this.api.view(this.target()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (v) => {
        const before = this.view()?.analyses[0]?.id;
        const isFirst = this.view() === null;
        this.view.set(v);
        this.error.set(null);
        if (!isFirst && v.analyses[0]?.id !== before) this.changed.emit();
        if (v.running || v.busy) this.timer = setTimeout(() => this.load(), POLL_MS);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        // Eine laufende Analyse geht im Backend weiter.
        if (this.view()?.running) this.timer = setTimeout(() => this.load(), POLL_MS);
      },
    });
  }

  protected pick(id: AiProviderId): void {
    this.picked.set(id);
    this.chosen.set('');
    this.models.set([]);
    this.input.set(null);
  }

  /** Die Liste fragt die App erst ab, wenn jemand sie öffnet. */
  protected loadModels(open: boolean): void {
    if (open && this.models().length === 0) this.api.models(this.provider().id).subscribe({ next: (m) => this.models.set(m), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected setPosts(on: boolean): void {
    this.posts.set(on);
    this.input.set(null);
  }

  /** Danach steht das Ergebnis gleich da. */
  protected start(): void {
    const last = this.latest();
    if (this.blend()?.state === 'Active' && last?.provider === this.provider().id && !payAgain(last.createdAtUtc)) return;
    this.open.set(true);
    this.run(this.api.start(this.target(), this.provider().id, this.chosen(), this.sendsPosts()));
  }

  /** Gilt für die gerade gewählte KI. */
  protected setRenewal(renewal: AiRenewal): void {
    this.run(this.api.saveRenewal(this.target(), renewal, this.provider().id, this.chosen(), this.sendsPosts()).pipe(switchMap(() => (renewal === 'Off' ? of(null) : this.api.renew(this.target())))));
  }

  protected showInput(open: boolean): void {
    if (!open) this.input.set(null);
    else this.api.input(this.target(), this.provider().id, this.sendsPosts()).subscribe({ next: (i) => this.input.set(i), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected removeKey(): void {
    const { id, name } = this.provider();
    if (confirm(removeQuestion(name))) this.keys.remove(id).subscribe({ error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected remove(analysis: AiAnalysis): void {
    if (confirm('Diese Analyse löschen? Sie zählt dann auch nicht mehr in der Bilanz.')) this.run(this.api.remove(analysis.id));
  }

  private sendsPosts(): boolean {
    return this.view()!.posts !== null && this.posts();
  }

  private run(action: Observable<unknown>): void {
    action.subscribe({ next: () => this.load(), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
