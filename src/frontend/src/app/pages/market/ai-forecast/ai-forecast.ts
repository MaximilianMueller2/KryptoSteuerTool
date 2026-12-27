import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { AiAnalysis, AiApi, AiInput, AiModel, AiProviderId, AiRenewal, AiView } from '../../../core/api/ai-api';
import { AiBlend } from '../../../core/api/forecast-api';
import { errorMessage } from '../../../core/api/ks-api';
import { AiKey } from '../ai-key/ai-key';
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
  imports: [AiKey, AiReport, AiStatus, DatePipe, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, RouterLink],
  templateUrl: './ai-forecast.html',
  styleUrl: './ai-forecast.scss',
})
export class AiForecast implements OnInit {
  private readonly api = inject(AiApi);
  /** Ob die jüngste Analyse noch in der Prognose steckt. */
  readonly blend = input<AiBlend | null>(null);
  /** Eine Analyse kam hinzu oder wurde gelöscht. */
  readonly changed = output();
  protected readonly renewals = RENEWALS;

  private asked = false;
  private timer: ReturnType<typeof setTimeout> | undefined;

  protected readonly view = signal<AiView | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly input = signal<AiInput | null>(null);
  /** Einrichtung geöffnet, solange noch kein Anbieter verbunden ist. */
  protected readonly setup = signal(false);
  protected readonly posts = signal(true);
  protected readonly models = signal<AiModel[]>([]);
  protected readonly model = signal('');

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

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    clearTimeout(this.timer);
    this.api.view().subscribe({
      next: (v) => {
        const before = this.view()?.analyses[0]?.id;
        const isFirst = this.view() === null;
        this.view.set(v);
        this.error.set(null);
        if (!isFirst && v.analyses[0]?.id !== before) this.changed.emit();
        if (v.running) this.timer = setTimeout(() => this.load(), POLL_MS);
        else if (v.renewal !== 'Off' && !this.asked) this.renew();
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
    this.model.set('');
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

  protected start(): void {
    this.run(this.api.start(this.provider().id, this.model(), this.sendsPosts()));
  }

  /** Gilt für die gerade gewählte KI. */
  protected setRenewal(renewal: AiRenewal): void {
    this.asked = false;
    this.run(this.api.saveRenewal(renewal, this.provider().id, this.model(), this.sendsPosts()));
  }

  protected showInput(open: boolean): void {
    if (!open) this.input.set(null);
    else this.api.input(this.provider().id, this.sendsPosts()).subscribe({ next: (i) => this.input.set(i), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected removeKey(): void {
    const { id, name } = this.provider();
    if (confirm(`Schlüssel für ${name} entfernen? Gespeicherte Analysen bleiben. Beim Anbieter bleibt der Schlüssel gültig, bis du ihn dort löschst.`)) this.run(this.api.removeKey(id));
  }

  protected remove(analysis: AiAnalysis): void {
    if (confirm('Diese Analyse löschen? Sie zählt dann auch nicht mehr in der Bilanz.')) this.run(this.api.remove(analysis.id));
  }

  /** Einmal je Besuch; ob wirklich eine Analyse fällig ist, entscheidet das Backend. */
  private renew(): void {
    this.asked = true;
    this.api.renew().subscribe({ next: ({ started }) => started && this.load(), error: () => undefined });
  }

  private sendsPosts(): boolean {
    return this.view()!.posts !== null && this.posts();
  }

  private run(action: Observable<unknown>): void {
    action.subscribe({ next: () => this.load(), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
