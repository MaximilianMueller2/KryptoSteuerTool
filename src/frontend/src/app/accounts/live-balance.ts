import { Component, input } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { AccountBalance } from '../api/models';

/** Aktueller Kontostand direkt von der Börse: ungefährer Gesamtwert, auf Wunsch die einzelnen Coins. */
@Component({
  selector: 'ks-live-balance',
  imports: [DatePipe, DecimalPipe, MatIconModule],
  template: `
    @let b = balance();
    @if (b.error) {
      <p class="muted" data-testid="balance-error">{{ b.error }}</p>
    } @else {
      <div class="balance" data-testid="live-balance">
        <p class="label muted"><ng-container i18n="@@balance.now">Kontostand bei {{ exchange() }}</ng-container> · {{ b.atUtc | date: 'HH:mm' }} <ng-container i18n="@@balance.clock">Uhr</ng-container></p>
        @if (b.totalEur !== null) {
          <p class="total" data-testid="balance-total"><ng-container i18n="@@balance.about">ca.</ng-container>&ngsp;{{ b.totalEur | number: '1.2-2' }} €</p>
        } @else {
          <p class="total" i18n="@@balance.noValue">Wert unbekannt</p>
        }
        @if (b.withoutPrice.length > 0) {
          <p class="muted small" data-testid="balance-unpriced"><ng-container i18n="@@balance.unpriced">Ohne Kurs, nicht im Betrag enthalten:</ng-container>&ngsp;{{ b.withoutPrice.join(', ') }}</p>
        }
        @if (b.items.length > 0) {
          <details class="more">
            <summary>{{ b.items.length === 1 ? '1 Guthaben anzeigen' : b.items.length + ' Guthaben anzeigen' }}</summary>
            <table class="data" data-testid="balance-items">
              <tbody>
                @for (i of b.items; track i.asset) {
                  <tr>
                    <td><strong>{{ i.asset }}</strong></td><td class="num">{{ i.amount | number: '1.0-8' }}</td>
                    <td class="num">@if (i.eurValue !== null) { {{ i.eurValue | number: '1.2-2' }} € } @else { <span class="muted" i18n="@@balance.noPrice">kein Kurs</span> }</td>
                  </tr>
                }
              </tbody>
            </table>
            <p class="muted small note"><ng-container i18n="@@balance.note">Richtwert zum aktuellen Kurs von Bitvavo.</ng-container>
              @if (futures()) { &ngsp;<ng-container i18n="@@balance.futures">Gewinne und Verluste offener Futures-Positionen sind nicht enthalten.</ng-container> }</p>
          </details>
        }
      </div>
    }
  `,
  styles: `
    :host { display: block; margin-top: 12px; }
    p { margin: 0; }
    .label, .small { font: var(--mat-sys-body-small); }
    .total { font: var(--mat-sys-headline-small); font-variant-numeric: tabular-nums; }
    .more { margin-top: 4px; }
    .note { margin-top: 8px; }
    table { max-width: 480px; }
  `,
})
export class LiveBalance {
  readonly balance = input.required<AccountBalance>();
  /** Anzeigename der Börse. */
  readonly exchange = input.required<string>();
  /** Ob dort Futures gehandelt werden können; ihr offener Gewinn fehlt im Kontostand. */
  readonly futures = input(false);
}
