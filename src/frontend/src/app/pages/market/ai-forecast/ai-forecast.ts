import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { AiAnalysis, AiApi, AiInput, AiModel, AiProviderId, AiView } from '../../../core/api/ai-api';
import { errorMessage } from '../../../core/api/ks-api';
import { AiKey } from '../ai-key/ai-key';
import { AiReport } from '../ai-report/ai-report';
import { recordText } from '../ai-readings';

/** So oft fragt die Seite nach, solange eine Analyse läuft. */
const POLL_MS = 5_000;
/** Ab diesem Alter in Tagen ist die kürzeste Spanne der Analyse abgelaufen. */
const OLD_DAYS = 7;

/** KI als Ergänzung der Prognose: prüft und korrigiert die Rechnung der App. Läuft nur auf Knopfdruck und zeigt vorher, was gesendet wird. */
@Component({
  selector: 'ks-ai-forecast',
  imports: [AiKey, AiReport, DatePipe, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, RouterLink],
  templateUrl: './ai-forecast.html',
  styleUrl: './ai-forecast.scss',
})
export class AiForecast implements OnInit {
  private readonly api = inject(AiApi);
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
  protected readonly age = computed(() => {
    const at = this.latest()?.createdAtUtc;
    const days = at ? Math.floor((Date.now() - Date.parse(at)) / 86_400_000) : 0;
    return days >= OLD_DAYS ? days : null;
  });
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
        this.view.set(v);
        this.error.set(null);
        if (v.running) this.timer = setTimeout(() => this.load(), POLL_MS);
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

  private sendsPosts(): boolean {
    return this.view()!.posts !== null && this.posts();
  }

  private run(action: Observable<unknown>): void {
    action.subscribe({ next: () => this.load(), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
