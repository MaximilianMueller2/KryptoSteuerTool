import { Component, computed, input, output } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Connection } from '../../../../core/api/models';
import { isLive } from '../../../../core/freshness/stale-accounts';

/** Der eine Knopf für die Verbindung, immer oben rechts auf der Karte: Er sagt, wie das Konto aktuell bleibt, und öffnet das Fenster dazu. */
@Component({
  selector: 'ks-connection-badge',
  imports: [DatePipe, MatButtonModule, MatIconModule],
  templateUrl: './connection-badge.html',
  styleUrl: './connection-badge.scss',
})
export class ConnectionBadge {
  readonly connection = input<Connection>();
  /** Für diese Börse gibt es einen automatischen Abruf. */
  readonly possible = input(false);
  /** Name des Kontos für Vorleseprogramme. */
  readonly name = input.required<string>();
  readonly opened = output<void>();

  /** Bank, Skript und Wallet liefern nur den Stand, keine Buchungen. */
  protected readonly bookings = computed(() => !!this.connection() && isLive(this.connection()!));
  protected readonly state = computed(() => {
    const c = this.connection();
    if (!c) return this.possible() ? 'possible' : 'file';
    return c.error ? 'failed' : c.running ? 'running' : isLive(c) ? 'live' : 'bank';
  });
}
