import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, Subject, tap } from 'rxjs';
import { AiApi, AiProvider, AiProviderId } from '../api/ai-api';

/** Welche KI verbunden ist, für die ganze App: Ein Schlüssel gilt überall, egal wo er eingetragen wurde. */
@Injectable({ providedIn: 'root' })
export class AiStore {
  private readonly api = inject(AiApi);
  /** `null`, solange der Stand nicht bekannt ist. */
  readonly providers = signal<AiProvider[] | null>(null);
  /** Namen der verbundenen Anbieter. */
  readonly connected = computed(() => (this.providers() ?? []).filter((p) => p.hasKey).map((p) => p.name));
  /** Ein Schlüssel kam hinzu oder fiel weg; offene Seiten laden dann neu. */
  readonly changed = new Subject<void>();

  load(): void {
    this.api.providers().subscribe({ next: (p) => this.providers.set(p), error: () => undefined });
  }

  save(id: AiProviderId, key: string): Observable<unknown> {
    return this.api.saveKey(id, key).pipe(tap(() => this.set(id, true)));
  }

  remove(id: AiProviderId): Observable<unknown> {
    return this.api.removeKey(id).pipe(tap(() => this.set(id, false)));
  }

  private set(id: AiProviderId, hasKey: boolean): void {
    this.providers.update((list) => list?.map((p) => (p.id === id ? { ...p, hasKey } : p)) ?? null);
    this.changed.next();
  }
}

export const removeQuestion = (name: string): string => `Schlüssel für ${name} entfernen? Gespeicherte Analysen bleiben. Beim Anbieter bleibt der Schlüssel gültig, bis du ihn dort löschst.`;
