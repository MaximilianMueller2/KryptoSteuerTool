import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { DOCUMENT, DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { Account, ScalableStatus } from '../../../../core/api/models';
import { poll } from '../../../../core/live/poll';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { SyncRuns } from '../sync-runs/sync-runs';

/** So oft schaut die geöffnete Anleitung nach, ob der erste Abruf angekommen ist. */
export const WAIT_MS = 5000;
/** Adressen, die das Skript ohne Angabe selbst findet. */
const KNOWN = ['http://localhost:4200', 'http://127.0.0.1:4200'];

/** Befehl für das Skript; läuft die App woanders, steht ihre Adresse dabei. */
export const commandFor = (origin: string, automatic: boolean) =>
  `powershell -ExecutionPolicy Bypass -File .\\scalable-abruf.ps1${automatic ? ' -Automatisch' : ''}${KNOWN.includes(origin) ? '' : ` -App ${origin}`}`;

/** Scalable verbinden: Das offizielle Programm des Brokers fragt ab, ein Skript reicht die Antwort weiter. Die Anmeldung sieht die App nie. */
@Component({
  selector: 'ks-scalable-connection',
  imports: [DatePipe, MatButtonModule, MatIconModule, SyncRuns],
  templateUrl: './scalable-connection.html',
  styleUrl: './scalable-connection.scss',
})
export class ScalableConnection {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);
  private readonly origin = inject(DOCUMENT).location.origin;

  readonly account = input.required<Account>();
  readonly expanded = input(false);
  readonly changed = output<void>();
  readonly failed = output<string | null>();

  protected readonly status = signal<ScalableStatus | null>(null);
  protected readonly opened = signal(false);
  protected readonly busy = signal(false);
  protected readonly copied = signal(false);
  protected readonly command = commandFor(this.origin, true);
  protected readonly once = commandFor(this.origin, false);

  private readonly connection = computed(() => this.connections.of(this.account().id));
  protected readonly connected = computed(() => !!this.connection());
  /** Jeder Abruf des Skripts ändert diesen Zeitpunkt; dann gilt auch hier ein neuer Stand. */
  private readonly syncedAt = computed(() => this.connection()?.lastSyncAtUtc);

  constructor() {
    effect(() => {
      this.syncedAt();
      if (this.connected()) untracked(() => this.load());
      else this.status.set(null);
    });
    poll(WAIT_MS, () => (this.opened() && !this.connected() ? this.api.connections() : null), (v) => {
      if (!v.accounts.some((a) => a.accountId === this.account().id)) return;
      this.connections.reload();
      this.changed.emit();
    });
  }

  private load(): void {
    this.api.scalableStatus(this.account().id).subscribe({ next: (s) => this.status.set(s), error: (e: unknown) => this.failed.emit(errorMessage(e)) });
  }

  protected copy(): void {
    void navigator.clipboard?.writeText(this.command).then(() => this.copied.set(true));
  }

  protected remove(): void {
    if (!confirm('Verbindung zu Scalable trennen? Deine Buchungen bleiben erhalten. Den stündlichen Abruf schaltest du mit „-Beenden“ ab.')) return;
    this.busy.set(true);
    this.failed.emit(null);
    this.api.deleteCredentials(this.account().id, 'scalable').subscribe({
      next: () => {
        this.busy.set(false);
        this.connections.reload();
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.failed.emit(errorMessage(e));
      },
    });
  }
}
