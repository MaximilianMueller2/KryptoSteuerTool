import { Component, computed, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ExchangeSyncResult } from '../../../core/api/models';

/** So viele Coins zeigt die Tabelle, bevor der Rest eingeklappt wird. */
const VISIBLE = 5;

/** Ergebnis eines Börsen-Abgleichs: was neu ist und ob der Bestand bei der Börse zu den gespeicherten Buchungen passt. */
@Component({
  selector: 'ks-sync-result',
  imports: [DecimalPipe, MatButtonModule, MatIconModule],
  templateUrl: './sync-result.html',
  styleUrl: './sync-result.scss',
})
export class SyncResult {
  readonly result = input.required<ExchangeSyncResult>();
  /** Anzeigename der Börse. */
  readonly exchange = input('Bitget');
  /** Ob die API nur die letzten 90 Tage liefert (Bitget); dann fehlen meist ältere Buchungen. */
  readonly limited = input(true);

  protected readonly all = signal(false);

  /** Fehlende und überzählige Mengen als positive Zahl mit Klartext statt Vorzeichen, alphabetisch nach Coin. */
  protected readonly rows = computed(() =>
    this.result()
      .balanceMismatches.map((m) => ({
        symbol: m.symbol, exchange: m.exchangeBalance, app: m.computedHolding, missing: m.difference > 0, amount: Math.abs(m.difference),
      }))
      .sort((a, b) => a.symbol.localeCompare(b.symbol, 'de')),
  );

  protected readonly visible = computed(() => (this.all() ? this.rows() : this.rows().slice(0, VISIBLE)));
}
