import { Component, computed, input, output } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { Connection } from '../../../../core/api/models';
import { isLive } from '../../../../core/freshness/stale-accounts';

/** Auf einen Blick, wie ein Konto aktuell bleibt: laufend, auf Wunsch laufend oder nur per Datei. */
@Component({
  selector: 'ks-connection-badge',
  imports: [DatePipe, MatIconModule],
  templateUrl: './connection-badge.html',
  styleUrl: './connection-badge.scss',
})
export class ConnectionBadge {
  readonly connection = input<Connection>();
  /** Für diese Börse gibt es einen automatischen Abruf. */
  readonly possible = input(false);
  readonly connect = output<void>();

  protected readonly state = computed(() => {
    const c = this.connection();
    if (!c) return this.possible() ? 'possible' : 'file';
    return c.error ? 'failed' : c.running ? 'running' : isLive(c) ? 'live' : 'bank';
  });
}
