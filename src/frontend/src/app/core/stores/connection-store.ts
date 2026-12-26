import { DOCUMENT, DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { KsApi } from '../api/ks-api';
import { Connection, Connections } from '../api/models';
import { OverviewStore } from './overview-store';

/** So oft fragt die Oberfläche nach, solange ein Abruf läuft. */
const POLL_MS = 2000;

/**
 * Hält alle angebundenen Konten aktuell: beim Öffnen der App und wenn man zu ihr zurückkehrt. Der Server lässt Konten aus, die er in den
 * letzten 15 Minuten schon abgerufen hat. Seiten laden ihre Daten neu, sobald sich `finished` ändert.
 */
@Injectable({ providedIn: 'root' })
export class ConnectionStore {
  private readonly api = inject(KsApi);
  private readonly overview = inject(OverviewStore);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);
  private timer: ReturnType<typeof setTimeout> | undefined;

  private readonly view = signal<Connections | null>(null);
  readonly running = computed(() => !!this.view()?.running);
  readonly finished = signal(0);

  start(): void {
    const onVisible = () => {
      if (this.document.visibilityState === 'visible') this.refresh();
    };
    this.document.addEventListener('visibilitychange', onVisible);
    this.destroyRef.onDestroy(() => {
      this.document.removeEventListener('visibilitychange', onVisible);
      clearTimeout(this.timer);
    });
    this.refresh();
  }

  of(accountId: string): Connection | undefined {
    return this.view()?.accounts.find((a) => a.accountId === accountId);
  }

  private refresh(): void {
    this.api.refreshConnections().subscribe({ next: (v) => this.take(v), error: () => this.stop() });
  }

  /** Stand neu lesen, ohne einen Abruf zu starten (z. B. nach „Jetzt abrufen“). */
  reload(): void {
    this.api.connections().subscribe({ next: (v) => this.take(v), error: () => this.stop() });
  }

  private take(next: Connections): void {
    const wasRunning = this.running();
    this.view.set(next);
    clearTimeout(this.timer);
    if (next.running) {
      this.timer = setTimeout(() => this.reload(), POLL_MS);
    } else if (wasRunning) {
      this.finished.update((n) => n + 1);
      this.overview.refresh();
    }
  }

  /** Server nicht erreichbar: Das meldet schon die Übersicht; hier nur nicht ewig „wird aktualisiert“ zeigen. */
  private stop(): void {
    clearTimeout(this.timer);
    this.view.update((v) => (v ? { ...v, running: false } : v));
  }
}
