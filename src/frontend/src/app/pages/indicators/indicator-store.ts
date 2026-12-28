import { Injectable, inject, signal } from '@angular/core';
import { IndicatorApi, IndicatorBoard } from '../../core/api/indicator-api';
import type { ClassId } from '../../core/navigation/areas';

/** Werte und Zeugnisse je Klasse, gemeinsam für Auswahl und Schaubilder. */
@Injectable({ providedIn: 'root' })
export class IndicatorStore {
  private readonly api = inject(IndicatorApi);
  private readonly boards = signal<Partial<Record<ClassId, IndicatorBoard>>>({});
  private readonly failures = signal<Partial<Record<ClassId, boolean>>>({});
  private readonly asked = new Set<ClassId>();

  board(kind: ClassId): IndicatorBoard | null {
    return this.boards()[kind] ?? null;
  }

  failed(kind: ClassId): boolean {
    return !!this.failures()[kind];
  }

  /** Zeigt sofort den letzten Stand und holt einen neuen; läuft schon eine Anfrage, genügt sie. */
  load(kind: ClassId): void {
    if (this.asked.has(kind)) return;
    this.asked.add(kind);
    const done = (failed: boolean) => {
      this.asked.delete(kind);
      this.failures.update((f) => ({ ...f, [kind]: failed }));
    };
    this.api.board(kind).subscribe({
      next: (b) => {
        this.boards.update((all) => ({ ...all, [kind]: b }));
        done(false);
      },
      error: () => done(true),
    });
  }
}
