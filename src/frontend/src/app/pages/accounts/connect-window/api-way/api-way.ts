import { Component, computed, effect, input, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { errorMessage } from '../../../../core/api/ks-api';
import { ConnectionStatus, ExchangeSyncResult } from '../../../../core/api/models';
import { StepFrame } from '../../../../core/steps/step-frame/step-frame';
import { ApiAccess } from '../../account-catalog';
import { SyncResult } from '../../sync-result/sync-result';
import { SyncRuns } from '../sync-runs/sync-runs';
import { Way } from '../way';

/** Börse verbinden: Schlüssel bei der Börse anlegen, hier eintragen, fertig. Danach zeigt dieselbe Stelle den Stand der Verbindung. */
@Component({
  selector: 'ks-api-way',
  imports: [DatePipe, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, StepFrame, SyncResult, SyncRuns],
  templateUrl: './api-way.html',
  styleUrl: '../way.scss',
})
export class ApiWay extends Way {
  readonly access = input.required<ApiAccess>();

  protected readonly status = signal<ConnectionStatus | null>(null);
  protected readonly result = signal<ExchangeSyncResult | null>(null);
  /** Eingaben nach dem Namen der Angabe; welche es sind, nennt die Börse. */
  protected readonly creds = signal<Record<string, string>>({});
  /** Der Schlüssel bei der Börse ist angelegt, jetzt wird er eingetragen. */
  private readonly entering = signal(false);
  /** Eben erst verbunden. */
  protected readonly fresh = signal(false);

  private readonly id = computed(() => this.account().id);
  protected readonly view = computed(() => (this.status()?.configured ? 'connected' : this.entering() ? 'enter' : 'create'));
  protected readonly heading = computed(() => {
    switch (this.view()) {
      case 'create': return `Schlüssel bei ${this.name()} anlegen`;
      case 'enter': return 'Schlüssel hier eintragen';
      default: return this.fresh() ? `${this.name()} ist verbunden` : `Verbindung zu ${this.name()}`;
    }
  });
  protected readonly credsComplete = computed(() => (this.status()?.fields ?? []).every((f) => this.creds()[f.name]?.trim()));

  constructor() {
    super();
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

  protected next(): void {
    if (this.busy()) return;
    if (this.view() === 'create') this.entering.set(true);
    else if (this.view() === 'connected') this.closed.emit();
    else if (this.credsComplete()) this.save();
  }

  protected previous(): void {
    if (this.entering()) this.entering.set(false);
    else this.back.emit();
  }

  private save(): void {
    const c = this.creds();
    const body = Object.fromEntries((this.status()?.fields ?? []).map((f) => [f.name, (c[f.name] ?? '').trim()]));
    this.run(this.api.saveCredentials(this.id(), this.access().key, body), (s) => {
      // Geheimnisse sofort aus dem Formular entfernen; sie liegen nur noch verschlüsselt auf dem Server.
      this.creds.set({});
      this.fresh.set(true);
      this.status.set(s);
      // Gleich die Buchungen holen; niemand soll dafür einen zweiten Knopf suchen müssen.
      this.sync();
    });
  }

  protected sync(): void {
    const done = () => {
      this.load();
      this.reload();
    };
    this.run(this.api.syncAccount(this.id(), this.access().key), (result) => {
      this.result.set(result);
      done();
    }, done);
  }

  protected removeKey(): void {
    if (!confirm('Verbindung trennen? Für den nächsten Abruf musst du den Schlüssel neu eintragen. Deine Buchungen bleiben erhalten.')) return;
    this.run(this.api.deleteCredentials(this.id(), this.access().key), () => {
      this.entering.set(false);
      this.fresh.set(false);
      this.result.set(null);
      this.load();
      this.reload();
    });
  }
}
