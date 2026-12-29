import { DOCUMENT, DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { KsApi } from '../api/ks-api';
import { Connection, Connections } from '../api/models';
import { isLive } from '../freshness/stale-accounts';
import { poll } from '../live/poll';
import { OverviewStore } from './overview-store';

/** So oft fragt die Oberfläche nach, solange ein Abruf läuft. */
const POLL_MS = 2000;
/** So oft prüft die geöffnete App die Kontostände der angebundenen Börsen. */
export const WATCH_MS = 10_000;

/**
 * Hält alle angebundenen Konten aktuell: beim Öffnen der App und wenn man zu ihr zurückkehrt. Der Server lässt Konten aus, die er in den
 * letzten 15 Minuten schon abgerufen hat. Danach prüft sie laufend die Kontostände; ändert sich einer, holt der Server die Buchungen dazu.
 * Seiten laden ihre Daten neu, sobald sich `finished` ändert, und Kontostände, sobald sich `balancesAt` ändert.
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
  /** Zeitpunkt des neuesten Kontostands. */
  readonly balancesAt = computed(() => this.view()?.accounts.map((a) => a.balanceAtUtc ?? '').sort().at(-1) || null);
  /** Angebundene Konten für die Anzeige oben; `null` ohne Anbindung. Bank, Broker und Wallet bringen nur ab und zu einen Stand, „live“ sind sie nie. */
  readonly live = computed(() => {
    const accounts = this.view()?.accounts ?? [];
    const live = accounts.filter(isLive).length;
    const count = live || accounts.length;
    return accounts.length ? { text: `${count === 1 ? '1 Konto' : `${count} Konten`} ${live ? 'live' : 'verbunden'}`, failed: accounts.some((a) => a.error) } : null;
  });

  constructor() {
    poll(WATCH_MS, () => (this.live() && !this.running() ? this.api.watchConnections() : null), (v) => this.take(v));
  }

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

  /** Alle angebundenen Konten. */
  readonly all = computed<Connection[]>(() => this.view()?.accounts ?? []);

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

  /** Es kamen Buchungen auf anderem Weg dazu, z. B. aus dem Export-Ordner: Alle Seiten laden neu. */
  arrived(): void {
    this.finished.update((n) => n + 1);
    this.overview.refresh();
  }

  /** Ein kurzer Abruf ist oft schon fertig, bevor wieder nachgefragt wird; dann verrät ihn nur sein neuer Zeitpunkt. */
  private take(next: Connections): void {
    const wasRunning = this.running();
    const before = this.view();
    this.view.set(next);
    clearTimeout(this.timer);
    if (next.running) {
      this.timer = setTimeout(() => this.reload(), POLL_MS);
    } else if (wasRunning || synced(before, next)) {
      this.arrived();
    }
  }

  /** Server nicht erreichbar: Das meldet schon die Übersicht; hier nur nicht ewig „wird aktualisiert“ zeigen. */
  private stop(): void {
    clearTimeout(this.timer);
    this.view.update((v) => (v ? { ...v, running: false } : v));
  }
}

const synced = (before: Connections | null, next: Connections): boolean =>
  next.accounts.some((a) => before?.accounts.some((b) => b.accountId === a.accountId && b.lastSyncAtUtc !== a.lastSyncAtUtc));
