import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { Account, BankMove, BankStatus } from '../../../../core/api/models';
import { ValuePick } from '../../../../core/navigation/value-pick/value-pick';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { BankSteps } from '../../bank-steps/bank-steps';
import { Leave } from '../../bank-steps/leave';
import { SyncRuns } from '../sync-runs/sync-runs';

/** Adresse, auf die der Browser nach der Anmeldung springt. Im Betrieb mit Docker führt sie in die App zurück, sonst wird sie eingefügt. */
export const RETURN_URL = 'https://localhost/zurueck';
/** So lange vor Ablauf erinnert die App ans Erneuern. */
const REMIND_DAYS = 14;

interface Key { applicationId: string; privateKey: string }

/** Bankkonto oder Trade Republic verbinden: Anmeldung auf der Seite der Bank statt API-Key, vermittelt von Enable Banking. */
@Component({
  selector: 'ks-bank-connection',
  imports: [DatePipe, DecimalPipe, NgTemplateOutlet, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, BankSteps, SyncRuns, ValuePick],
  templateUrl: './bank-connection.html',
  styleUrl: './bank-connection.scss',
})
export class BankConnection {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);
  private readonly leave = inject(Leave);

  readonly account = input.required<Account>();
  /** Name der Bank für die Texte. */
  readonly name = input.required<string>();
  readonly expanded = input(false);
  readonly changed = output<void>();
  readonly failed = output<string | null>();

  protected readonly returnUrl = RETURN_URL;
  protected readonly status = signal<BankStatus | null>(null);
  protected readonly opened = signal(false);
  protected readonly busy = signal(false);
  protected readonly copied = signal(false);
  /** Anmeldeseite der Bank, nur wenn der Browser danach nicht von selbst zurückfindet. */
  protected readonly loginUrl = signal<string | null>(null);
  protected readonly address = signal('');
  /** Banken zur Auswahl, wenn der Name nicht eindeutig ist („Sparkasse“). */
  protected readonly banks = signal<string[]>([]);
  protected readonly choices = computed(() => this.banks().map((name) => ({ id: name, name })));
  /** Gewählte Schlüsseldatei; sie bleibt bis zur Wahl der Bank nur hier im Speicher. */
  private key?: Key;
  protected readonly moves = signal<BankMove[] | null>(null);

  /** Beim Broker fehlt das Depot; bei einer Bank ist das Guthaben schon alles. */
  protected readonly broker = computed(() => this.account().type !== 'Bank');
  protected readonly bank = computed(() => this.status()?.bank ?? (this.name() === 'Andere Bank' ? 'deiner Bank' : this.name()));

  protected readonly connected = computed(() => !!this.connections.of(this.account().id));
  /** Auch nach einem Neuladen der Seite geht es dort weiter, wo man aufgehört hat. */
  protected readonly confirming = computed(() => !!this.loginUrl() || !!this.status()?.waiting);
  /** Nach Ablauf der Freigabe fragt die App nicht mehr, dann wäre jede Uhrzeit falsch. */
  protected readonly expired = computed(() => {
    const until = this.status()?.validUntil;
    return !!until && new Date(until).getTime() <= Date.now();
  });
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

  /** Führt eine Anfrage aus und zeigt, dass sie läuft; Fehler meldet die Seite. */
  private run<T>(request: Observable<T>, next: (value: T) => void, failed?: () => void): void {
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
        failed?.();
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

  protected start(key?: Key, bank?: string): void {
    this.key = key ?? this.key;
    this.run(this.api.startBank(this.account().id, this.key, bank), (r) => {
      this.banks.set(r.banks ?? []);
      this.loginUrl.set(r.returns ? null : r.url);
      if (!r.url) return;
      if (r.returns) {
        this.leave.to(r.url);
        return;
      }
      this.key = undefined;
      // Eine Adresse von einem früheren Versuch passt nicht zur neuen Anmeldung.
      this.address.set('');
    });
  }

  protected showMoves(open: boolean): void {
    if (open) this.api.bankMoves(this.account().id).subscribe({ next: (m) => this.moves.set(m), error: (e: unknown) => this.failed.emit(errorMessage(e)) });
  }

  protected confirm(): void {
    this.run(this.api.confirmBank(this.account().id, this.address().trim()), (s) => {
      this.status.set(s);
      this.loginUrl.set(null);
      this.address.set('');
      // Der erste Abruf folgt gleich; danach fragt nur noch die App selbst, alle acht Stunden.
      if (s.nextFetchAtUtc) this.refresh();
      else this.run(this.api.syncAccount(this.account().id, 'bank'), () => this.refresh());
    }, () => {
      // Jede Anmeldung gilt nur einmal. Der alte Link führte immer wieder zum selben Fehler, deshalb steht dort jetzt „Anmeldung neu starten“.
      // Fehlte nur die Freigabe, nennt der Stand jetzt genau diesen Schritt.
      this.loginUrl.set(null);
      this.load();
    });
  }

  /** Bricht nur die offene Anmeldung ab; eine bestehende Verbindung bleibt. */
  protected cancel(): void {
    this.run(this.api.cancelBank(this.account().id), () => {
      this.loginUrl.set(null);
      this.load();
    });
  }

  protected remove(): void {
    if (!confirm(`Verbindung zu ${this.bank()} trennen? ${this.broker() ? 'Deine Buchungen bleiben' : 'Deine bisherigen Umsätze bleiben'} erhalten.`)) return;
    this.run(this.api.deleteCredentials(this.account().id, 'bank'), () => {
      this.loginUrl.set(null);
      this.refresh();
    });
  }

  private refresh(): void {
    this.load();
    if (this.moves()) this.showMoves(true);
    this.connections.reload();
    this.changed.emit();
  }
}
