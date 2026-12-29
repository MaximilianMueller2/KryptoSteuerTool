import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { Account, BankStatus } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { SyncRuns } from '../sync-runs/sync-runs';

/** Adresse, auf die der Browser nach der Anmeldung springt. Dort muss nichts laufen: Gebraucht wird nur die Adresse selbst. */
export const RETURN_URL = 'https://localhost/zurueck';
/** So lange vor Ablauf erinnert die App ans Erneuern. */
const REMIND_DAYS = 14;

/** Trade Republic verbinden: Anmeldung auf der Seite der Bank statt API-Key, vermittelt von Enable Banking. */
@Component({
  selector: 'ks-bank-connection',
  imports: [DatePipe, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, SyncRuns],
  templateUrl: './bank-connection.html',
  styleUrl: './bank-connection.scss',
})
export class BankConnection {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);

  readonly account = input.required<Account>();
  readonly expanded = input(false);
  readonly changed = output<void>();
  readonly failed = output<string | null>();

  protected readonly returnUrl = RETURN_URL;
  protected readonly status = signal<BankStatus | null>(null);
  protected readonly opened = signal(false);
  protected readonly busy = signal(false);
  protected readonly copied = signal(false);
  /** Anmeldeseite der Bank; steht erst fest, wenn der Schlüssel geprüft ist. */
  protected readonly loginUrl = signal<string | null>(null);
  protected readonly address = signal('');

  protected readonly connected = computed(() => !!this.connections.of(this.account().id));
  /** Auch nach einem Neuladen der Seite geht es dort weiter, wo man aufgehört hat. */
  protected readonly confirming = computed(() => !!this.loginUrl() || !!this.status()?.waiting);
  protected readonly endsSoon = computed(() => {
    const until = this.status()?.validUntil;
    return !!until && new Date(until).getTime() - Date.now() < REMIND_DAYS * 86_400_000;
  });

  constructor() {
    // Ohne Verbindung fragt erst das Aufklappen nach; die meisten Konten brauchen das nie.
    effect(() => {
      const needed = this.connected() || this.opened() || this.expanded();
      this.connections.finished();
      if (needed) untracked(() => this.load());
    });
  }

  private load(): void {
    this.api.bankStatus(this.account().id).subscribe({ next: (s) => this.status.set(s), error: (e: unknown) => this.failed.emit(errorMessage(e)) });
  }

  /** Führt eine Anfrage aus und zeigt, dass sie läuft; Fehler erscheinen oben auf der Seite. */
  private run<T>(request: Observable<T>, next: (value: T) => void): void {
    this.busy.set(true);
    this.failed.emit(null);
    request.subscribe({
      next: (v) => {
        this.busy.set(false);
        next(v);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.failed.emit(errorMessage(e));
      },
    });
  }

  protected copy(): void {
    void navigator.clipboard?.writeText(this.returnUrl).then(() => this.copied.set(true));
  }

  /** Die Kennung der Anwendung ist der Dateiname; so muss niemand etwas abtippen. */
  protected async pick(event: Event): Promise<void> {
    const picker = event.target as HTMLInputElement;
    const file = picker.files?.[0];
    if (!file) return;
    const privateKey = await file.text();
    picker.value = '';
    const applicationId = /[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}/i.exec(file.name)?.[0];
    if (!applicationId) {
      this.failed.emit('Diese Datei passt nicht. Gesucht ist die Datei aus deinen Downloads, die mit „.pem“ endet und einen langen Namen aus Ziffern und Buchstaben hat.');
      return;
    }
    this.start({ applicationId, privateKey });
  }

  protected start(key?: { applicationId: string; privateKey: string }): void {
    this.run(this.api.startBank(this.account().id, key), (r) => this.loginUrl.set(r.url));
  }

  protected confirm(): void {
    this.run(this.api.confirmBank(this.account().id, this.address().trim()), (s) => {
      this.status.set(s);
      this.loginUrl.set(null);
      this.address.set('');
      this.sync();
    });
  }

  protected sync(): void {
    this.run(this.api.syncAccount(this.account().id, 'bank'), () => this.refresh());
  }

  protected remove(): void {
    if (!confirm('Verbindung zu Trade Republic trennen? Deine Buchungen bleiben erhalten.')) return;
    this.run(this.api.deleteCredentials(this.account().id, 'bank'), () => {
      this.loginUrl.set(null);
      this.refresh();
    });
  }

  private refresh(): void {
    this.load();
    this.connections.reload();
    this.changed.emit();
  }
}
