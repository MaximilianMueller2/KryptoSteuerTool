import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { Account, ConnectionStatus, ExchangeSyncResult } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { ApiAccess } from '../../account-catalog';
import { SyncRuns } from '../sync-runs/sync-runs';
import { SyncResult } from '../../sync-result/sync-result';

/** Anbindung einer Börse: Key hinterlegen oder entfernen, Buchungen abrufen und das Ergebnis des Abrufs zeigen. */
@Component({
  selector: 'ks-api-connection',
  imports: [DatePipe, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, SyncResult, SyncRuns],
  templateUrl: './api-connection.html',
  styleUrl: './api-connection.scss',
})
export class ApiConnection {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);

  readonly account = input.required<Account>();
  readonly access = input.required<ApiAccess>();
  /** Name der Börse für die Texte. */
  readonly exchange = input.required<string>();
  /** Beim leeren Konto steht das Formular offen, denn der Key ist dort der nächste Schritt. */
  readonly expanded = input(false);
  readonly changed = output<void>();
  readonly failed = output<string | null>();

  protected readonly status = signal<ConnectionStatus | null>(null);
  protected readonly result = signal<ExchangeSyncResult | null>(null);
  /** Eingaben nach dem Namen der Angabe; welche es sind, nennt die Börse. */
  protected readonly creds = signal<Record<string, string>>({});
  protected readonly busy = signal(false);

  private readonly id = computed(() => this.account().id);
  protected readonly credsComplete = computed(() => (this.status()?.fields ?? []).every((f) => this.creds()[f.name]?.trim()));

  constructor() {
    // Beim Öffnen und nach jedem automatischen Abruf.
    effect(() => {
      this.id();
      this.connections.finished();
      untracked(() => this.load());
    });
  }

  private load(): void {
    this.api.connectionStatus(this.id(), this.access().key).subscribe({ next: (s) => this.status.set(s), error: (e: unknown) => this.failed.emit(errorMessage(e)) });
  }

  /** Bitget meldet die Kontoart, Bybit die Plattform (bybit.eu oder bybit.com). */
  protected accountLabel(type: string): string {
    return { uta: 'Unified Trading Account', classic: 'klassisches Konto' }[type] ?? type;
  }

  /** `apiKey` heißt im Test `api-key`. */
  protected testId(name: string): string {
    return name.replace(/[A-Z]/g, (c) => `-${c.toLowerCase()}`);
  }

  protected setCred(field: string, value: string): void {
    this.creds.update((c) => ({ ...c, [field]: value }));
  }

  protected save(): void {
    this.busy.set(true);
    this.failed.emit(null);
    const c = this.creds();
    const body = Object.fromEntries((this.status()?.fields ?? []).map((f) => [f.name, (c[f.name] ?? '').trim()]));
    this.api.saveCredentials(this.id(), this.access().key, body).subscribe({
      next: (s) => {
        // Geheimnisse sofort aus dem Formular entfernen; sie liegen nur noch verschlüsselt auf dem Server.
        this.creds.set({});
        this.status.set(s);
        // Gleich die Buchungen holen; niemand soll dafür einen zweiten Knopf suchen müssen.
        this.sync();
      },
      error: (e: unknown) => {
        this.failed.emit(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected sync(): void {
    this.busy.set(true);
    this.failed.emit(null);
    const done = () => {
      this.busy.set(false);
      this.load();
      this.connections.reload();
      this.changed.emit();
    };
    this.api.syncAccount(this.id(), this.access().key).subscribe({
      next: (result) => {
        this.result.set(result);
        done();
      },
      error: (e: unknown) => {
        this.failed.emit(errorMessage(e));
        done();
      },
    });
  }

  protected removeKey(): void {
    if (!confirm('API-Key entfernen? Für den nächsten Abruf musst du ihn neu eintragen. Deine Buchungen bleiben erhalten.')) return;
    this.api.deleteCredentials(this.id(), this.access().key).subscribe({
      next: () => {
        this.load();
        this.connections.reload();
        this.changed.emit();
      },
      error: (e: unknown) => this.failed.emit(errorMessage(e)),
    });
  }
}
