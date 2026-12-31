import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, Subject, tap } from 'rxjs';
import { AiApi, AiProvider, AiProviderId } from '../api/ai-api';

/**
 * Ob die KI eingeschaltet ist, für die ganze App; jede Seite fragt hier nach.
 * Kommt der Zugang eines Tages anders zustande als über einen eigenen Schlüssel, ändert sich nur dieser Speicher und das Fenster „KI“.
 */
@Injectable({ providedIn: 'root' })
export class AiStore {
  private readonly api = inject(AiApi);
  /** `null`, solange der Stand nicht bekannt ist. */
  readonly providers = signal<AiProvider[] | null>(null);
  /** Die KI, mit der die App arbeitet; `null`, solange sie nicht eingeschaltet ist. */
  readonly active = computed(() => activeOf(this.providers()));
  /** KI ein- oder ausgeschaltet oder für die eigenen Finanzen erlaubt; offene Seiten laden dann neu. */
  readonly changed = new Subject<void>();

  load(): void {
    this.api.providers().subscribe({ next: (p) => this.providers.set(p), error: () => undefined });
  }

  save(key: string): Observable<unknown> {
    return this.api.saveKey(key).pipe(tap(() => this.set((p) => ({ ...p, hasKey: p.hasKey || !p.retired }))));
  }

  remove(id: AiProviderId): Observable<unknown> {
    return this.api.removeKey(id).pipe(tap(() => this.set((p) => ({ ...p, hasKey: p.hasKey && p.id !== id }))));
  }

  private set(change: (p: AiProvider) => AiProvider): void {
    this.providers.update((list) => list?.map(change) ?? null);
    this.changed.next();
  }
}

export const activeOf = (providers: AiProvider[] | null): AiProvider | null => providers?.find((p) => p.hasKey && !p.retired) ?? null;

export const removeQuestion = (name: string): string => `Schlüssel für ${name} entfernen? Gespeicherte Analysen bleiben. Beim Anbieter bleibt der Schlüssel gültig, bis du ihn dort löschst.`;
