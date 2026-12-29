import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { Account, AccountBalance, AccountLedgerStatus, AccountStats } from '../../../core/api/models';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { apiOf, countryName, missingInfo, platformLabel, providerOf, typeLabel } from '../account-catalog';
import { AccountForm, AccountFormValue } from '../account-form/account-form';
import { LedgerCard } from '../ledger-card/ledger-card';
import { LiveBalance } from '../live-balance/live-balance';
import { ProviderGuide } from '../provider-guide/provider-guide';
import { ProviderLogo } from '../provider-logo/provider-logo';
import { ApiConnection } from './api-connection/api-connection';
import { BankConnection } from './bank-connection/bank-connection';
import { ScalableConnection } from './scalable-connection/scalable-connection';
import { WalletConnection } from './wallet-connection/wallet-connection';
import { ConnectionBadge } from './connection-badge/connection-badge';

/** Ein Konto: Angaben fürs Finanzamt (bearbeitbar), Kontostand, Datenbestand und die Anbindung an die Börse. */
@Component({
  selector: 'ks-account-card',
  imports: [MatButtonModule, MatIconModule, AccountForm, ApiConnection, BankConnection, ConnectionBadge, LedgerCard, LiveBalance, ProviderGuide, ProviderLogo, ScalableConnection, WalletConnection],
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
  /** Fehlermeldung für die Seite; `null` räumt eine alte weg. */
  readonly failed = output<string | null>();

  protected readonly connecting = signal(false);
  protected readonly editing = signal(false);
  protected readonly busy = signal(false);

  protected readonly providerInfo = computed(() => providerOf(this.account().platform, this.account().type));
  protected readonly provider = computed(() => platformLabel(this.account().platform, this.account().type));
  protected readonly access = computed(() => apiOf(this.account().platform));
  /** Verbindung per Anmeldung bei der Bank statt per API-Key. */
  protected readonly bank = computed(() => !!this.providerInfo().bank);
  /** Verbindung über das offizielle Programm des Brokers. */
  protected readonly script = computed(() => !!this.providerInfo().script);
  /** Eigene Wallet: Der Stand kommt über die öffentliche Adresse. */
  protected readonly wallet = computed(() => this.account().type === 'Wallet');
  /** Bankkonto: Guthaben und Umsätze statt Buchungen, Datenbestand und Anleitung zum Hochladen. */
  protected readonly money = computed(() => this.account().type === 'Bank');
  protected readonly connection = computed(() => this.connections.of(this.account().id));
  /** Noch keine Buchungen: Dann steht die Anleitung offen, denn das ist der nächste Schritt. */
  protected readonly empty = computed(() => this.stats()?.transactions === 0);
  /** Verbundene Wallet ohne Buchungen: Sie zeigt ihren Stand, es drängt nichts. */
  protected readonly quiet = computed(() => this.wallet() && this.empty() && !!this.connection());
  protected readonly identifierLabel = computed(() => this.providerInfo().identifierLabel);
  protected readonly manualHint = computed(() => this.providerInfo().manualHint);
  protected readonly missing = computed(() => missingInfo(this.account()));

  /** „UID ergänzen“: eine einzige Stelle nennt, was fehlt, und führt gleich ins Formular. */
  protected readonly missingText = computed(() => `${this.missing().map((m) => (m === 'Kennung' ? this.identifierLabel() : m)).join(' und ')} ergänzen`);

  /** „Börse · Seychellen“; der Anbieter steht nur dabei, wenn er nicht schon im Namen oder in der Art steckt. */
  protected readonly subtitle = computed(() => {
    const account = this.account();
    const type = typeLabel(account.type);
    const known = `${type} ${account.name}`.toLowerCase().includes(this.provider().toLowerCase());
    return [type, known ? null : this.provider(), countryName(account.country)].filter((p) => !!p).join(' · ');
  });

  protected update(v: AccountFormValue): void {
    this.busy.set(true);
    this.failed.emit(null);
    this.api.updateAccount(this.account().id, { name: v.name, type: v.type, country: v.country, subAccount: v.subAccount, identifier: v.identifier }).subscribe({
      next: () => {
        this.busy.set(false);
        this.editing.set(false);
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.failed.emit(errorMessage(e));
      },
    });
  }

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
