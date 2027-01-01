import { Component, computed, inject, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { Account, AccountBalance, AccountLedgerStatus, AccountStats } from '../../../core/api/models';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { ACCOUNT_TYPES, countryName, missingInfo, platformLabel, providerOf } from '../account-catalog';
import { LedgerCard } from '../ledger-card/ledger-card';
import { LiveBalance } from '../live-balance/live-balance';
import { ProviderLogo } from '../provider-logo/provider-logo';
import { BankMoves } from './bank-moves/bank-moves';
import { ConnectionBadge } from './connection-badge/connection-badge';
import { ConnectionNotes } from './connection-notes/connection-notes';
import { automaticWay } from '../connect-window/ways';

/** Womit das Fenster zum Konto beginnt. */
export type CardAction = 'connect' | 'file' | 'edit';

/** Ein Konto: was es ist, was darauf liegt und wie aktuell das ist. Verbinden, Hochladen und Ändern geschieht im Fenster, das die Seite öffnet; Anleitungen stehen in der Hilfe. */
@Component({
  selector: 'ks-account-card',
  imports: [MatButtonModule, MatIconModule, MatMenuModule, RouterLink, BankMoves, ConnectionBadge, ConnectionNotes, LedgerCard, LiveBalance, ProviderLogo],
  templateUrl: './account-card.html',
  styleUrl: './account-card.scss',
})
export class AccountCard {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);

  readonly account = input.required<Account>();
  readonly stats = input<AccountStats>();
  readonly ledger = input<AccountLedgerStatus>();
  readonly balance = input<AccountBalance>();
  /** Angaben oder Buchungen haben sich geändert: Die Seite lädt neu. */
  readonly changed = output<void>();
  /** Das Fenster zu diesem Konto soll aufgehen. */
  readonly action = output<CardAction>();
  /** Fehlermeldung für die Seite; `null` räumt eine alte weg. */
  readonly failed = output<string | null>();

  protected readonly providerInfo = computed(() => providerOf(this.account().platform, this.account().type));
  protected readonly provider = computed(() => platformLabel(this.account().platform, this.account().type));
  /** Ob sich das Konto von selbst aktuell halten kann. */
  protected readonly automatic = computed(() => automaticWay(this.providerInfo()) !== null);
  protected readonly futures = computed(() => this.providerInfo().api?.key === 'bitget');
  /** Eigene Wallet: Der Stand kommt über die öffentliche Adresse. */
  protected readonly wallet = computed(() => this.account().type === 'Wallet');
  /** Bankkonto: Guthaben und Umsätze statt Buchungen, und Datenbestand. */
  protected readonly money = computed(() => this.account().type === 'Bank');
  protected readonly connection = computed(() => this.connections.of(this.account().id));
  protected readonly empty = computed(() => this.stats()?.transactions === 0);
  /** Verbundene Wallet ohne Buchungen: Sie zeigt ihren Stand, es drängt nichts. */
  protected readonly quiet = computed(() => this.wallet() && this.empty() && !!this.connection());
  protected readonly identifierLabel = computed(() => this.providerInfo().identifierLabel);
  protected readonly missing = computed(() => missingInfo(this.account()));

  /** „UID ergänzen“: eine einzige Stelle nennt, was fehlt, und führt gleich zu den Angaben. */
  protected readonly missingText = computed(() => `${this.missing().map((m) => (m === 'Kennung' ? this.identifierLabel() : m)).join(' und ')} ergänzen`);

  /** Was für ein Konto das ist, mit Symbol; niemand soll raten müssen, ob Börse, Broker oder Wallet. */
  protected readonly kind = computed(() => ACCOUNT_TYPES.find((t) => t.value === this.account().type)!);
  /** „Seychellen“; der Anbieter steht nur dabei, wenn er nicht schon im Namen steckt. */
  protected readonly subtitle = computed(() => {
    const known = this.account().name.toLowerCase().includes(this.provider().toLowerCase());
    return [known ? null : this.provider(), countryName(this.account().country)].filter((p) => !!p).join(' · ');
  });

  /** Nur leere Konten lassen sich löschen; sonst erklärt die API, warum nicht. */
  protected remove(): void {
    if (!confirm(`Konto „${this.account().name}“ löschen?`)) return;
    this.failed.emit(null);
    this.api.deleteAccount(this.account().id).subscribe({
      next: () => this.changed.emit(),
      error: (e: unknown) => this.failed.emit(errorMessage(e)),
    });
  }
}
