import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FuturesAccount } from '../../../core/api/wealth-api';
import { marketName, totalsOf } from './futures-view';

/** Offene Futures je Konto: Richtung, Hebel, gebundene Sicherheit und Ergebnis bis jetzt. Unbekanntes heißt unbekannt, nie „nichts offen“. */
@Component({
  selector: 'ks-open-futures',
  imports: [DecimalPipe, RouterLink],
  templateUrl: './open-futures.html',
  styleUrl: './open-futures.scss',
})
export class OpenFutures {
  readonly accounts = input.required<FuturesAccount[]>();

  protected readonly known = computed(() => this.accounts().filter((a) => a.positions !== null));
  protected readonly unknown = computed(() => this.accounts().filter((a) => a.positions === null));
  protected readonly totals = computed(() => totalsOf(this.accounts()));
  protected readonly marketName = marketName;
}
