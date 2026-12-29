import { Component, computed, input } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { AccountBalance } from '../../../core/api/models';

/** Aktueller Kontostand direkt von der Börse: ungefährer Gesamtwert, auf Wunsch die einzelnen Coins. */
@Component({
  selector: 'ks-live-balance',
  imports: [DatePipe, DecimalPipe, MatIconModule],
  templateUrl: './live-balance.html',
  styleUrl: './live-balance.scss',
})
export class LiveBalance {
  readonly balance = input.required<AccountBalance>();
  /** Anzeigename der Börse. */
  readonly exchange = input.required<string>();
  /** Ob dort Futures gehandelt werden können; ihr offener Gewinn fehlt im Kontostand. */
  readonly futures = input(false);
  /** Eigene Wallet: Den Stand nennt die Blockchain, kein Anbieter. */
  readonly wallet = input(false);
  /** Bankkonto: Das Guthaben ist alles, was es dort gibt. */
  readonly bank = input(false);
  /** Der Betrag ist nur das Geld auf dem Konto, das Depot steht daneben. */
  protected readonly cash = computed(() => !!this.balance().onlyCash || !!this.balance().papers);
}
