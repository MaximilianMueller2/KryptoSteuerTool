import { Directive, inject, input, output, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { Account } from '../../../core/api/models';
import { ConnectionStore } from '../../../core/stores/connection-store';

/** Was jeder Weg im Fenster „Konto verbinden“ gemeinsam hat: das Konto, die Schritte davor und wohin es danach geht. */
@Directive()
export abstract class Way {
  protected readonly api = inject(KsApi);
  protected readonly connections = inject(ConnectionStore);

  readonly account = input.required<Account>();
  /** Name des Anbieters für die Texte. */
  readonly name = input.required<string>();
  /** So viele Schritte lagen schon davor. */
  readonly before = input(0);
  /** Vom ersten Schritt geht es zurück zur Wahl des Wegs. */
  readonly backable = input(false);
  /** Der Rahmen löst einen anderen ab; der Blick springt zur neuen Überschrift. */
  readonly follows = input(false);

  readonly back = output<void>();
  /** Fertig oder abgebrochen: Das Fenster schließt. */
  readonly closed = output<void>();
  /** Der andere Weg: eine Datei hochladen. */
  readonly toFile = output<void>();
  /** Verbindung oder Buchungen haben sich geändert. */
  readonly changed = output<void>();
  /** Fehlermeldung für das Fenster; `null` räumt eine alte weg. */
  readonly failed = output<string | null>();

  protected readonly busy = signal(false);

  /** Führt eine Anfrage aus und zeigt, dass sie läuft. */
  protected run<T>(request: Observable<T>, next: (value: T) => void, failed?: () => void): void {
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

  /** Nach jeder Änderung an der Verbindung: Anzeige oben, Karte und Werte neu laden. */
  protected reload(): void {
    this.connections.reload();
    this.changed.emit();
  }
}
