import { Component, computed, effect, linkedSignal, signal, untracked } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { errorMessage } from '../../../../core/api/ks-api';
import { WalletStatus } from '../../../../core/api/models';
import { StepFrame } from '../../../../core/steps/step-frame/step-frame';
import { secretIn, secretWarning } from '../../../../core/wallet-secret';
import { SyncRuns } from '../sync-runs/sync-runs';
import { Way } from '../way';

/** Länger als eine Adresse sind nur Kontoschlüssel; Anfang und Ende genügen zum Wiedererkennen. */
const LONGEST_ADDRESS = 64;
const shorten = (text: string) => (text.length > LONGEST_ADDRESS ? `${text.slice(0, 10)}…${text.slice(-6)}` : text);

/** Eigene Wallet über ihre öffentliche Adresse ansehen: Der Stand kommt aus der Blockchain, Geheimes braucht es dafür nie. */
@Component({
  selector: 'ks-wallet-way',
  imports: [DatePipe, DecimalPipe, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, StepFrame, SyncRuns],
  templateUrl: './wallet-way.html',
  styleUrl: '../way.scss',
})
export class WalletWay extends Way {
  protected readonly status = signal<WalletStatus | null>(null);
  protected readonly fresh = signal(false);

  private readonly connection = computed(() => this.connections.of(this.account().id));
  protected readonly connected = computed(() => !!this.connection());
  private readonly syncedAt = computed(() => this.connection()?.lastSyncAtUtc);

  /** Die Adresse steht oft schon beim Konto; verbunden ist sie damit noch nicht. */
  private readonly suggestion = computed(() => (this.connected() ? '' : (this.account().identifier ?? '')));
  protected readonly address = linkedSignal(() => this.suggestion());
  protected readonly secret = computed(() => secretIn(this.address()));
  protected readonly secretText = computed(() => (this.secret() ? secretWarning(this.secret()!) : null));

  protected readonly rows = computed(() =>
    (this.status()?.addresses ?? []).map((a) => ({
      ...a, short: shorten(a.address), coins: Object.entries(a.balances).map(([asset, amount]) => ({ asset, amount })),
    })),
  );

  protected readonly heading = computed(() => (!this.status()?.configured ? 'Öffentliche Adresse eintragen' : this.fresh() ? 'Deine Wallet ist verbunden' : 'Adressen dieser Wallet'));

  constructor() {
    super();
    effect(() => {
      this.syncedAt();
      if (this.connected()) untracked(() => this.load());
      else this.status.set(null);
    });
  }

  private load(): void {
    this.api.walletStatus(this.account().id).subscribe({ next: (s) => this.status.set(s), error: (e: unknown) => this.failed.emit(errorMessage(e)) });
  }

  protected add(): void {
    const address = this.address().trim();
    if (!address || this.secret() || this.busy()) return;
    this.save([...this.known(), address], () => this.address.set(''));
  }

  protected drop(address: string): void {
    const rest = this.known().filter((a) => a !== address);
    if (rest.length === 0) this.disconnect();
    else if (confirm('Diese Adresse nicht mehr abfragen?')) this.save(rest);
  }

  protected refresh(): void {
    this.run(this.api.syncAccount(this.account().id, 'wallet'), () => {
      this.load();
      this.reload();
    });
  }

  protected disconnect(): void {
    if (!confirm('Verbindung zur Blockchain trennen? Die App vergisst die Adressen und ihren Stand. Deine Buchungen bleiben erhalten.')) return;
    this.run(this.api.deleteCredentials(this.account().id, 'wallet'), () => {
      this.status.set(null);
      this.fresh.set(false);
      this.reload();
    });
  }

  private known(): string[] {
    return this.status()?.addresses.map((a) => a.address) ?? [];
  }

  private save(addresses: string[], done?: () => void): void {
    this.run(this.api.saveWallet(this.account().id, addresses), (s) => {
      if (!this.status()?.configured) this.fresh.set(true);
      this.status.set(s);
      done?.();
      this.reload();
    });
  }
}
