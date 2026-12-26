import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../api/ks-api';
import { ConnectionStore } from '../api/connection-store';
import { OverviewStore } from '../api/overview-store';
import { Account, AccountLedgerStatus, AccountBalance, AccountStats, Balances, Connection, ConnectionStatus, ExchangeSyncResult, Holding } from '../api/models';
import { AccountForm, AccountFormValue } from './account-form';
import { BatchImport } from './batch-import';
import { LedgerCard } from './ledger-card';
import { LiveBalance } from './live-balance';
import { SyncResult } from './sync-result';
import { ApiAccess, apiOf, countryName, missingInfo, platformLabel, providerOf, typeIcon, typeLabel } from './account-catalog';

/**
 * Konten mit allen Angaben fürs Finanzamt (Name, Art, Anbieter, Land, Kennung), die Anbindung der Börsen, Kontostände und der heutige Bestand.
 */
@Component({
  selector: 'ks-accounts-page',
  imports: [
    DatePipe, DecimalPipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, AccountForm, BatchImport, LedgerCard, LiveBalance, SyncResult,
  ],
  template: `
    <div class="page-head">
      <div class="grow">
        <h1 i18n="@@accounts.title">Konten</h1>
        <p i18n="@@accounts.lead">Lade die Exporte deiner Börsen und Broker hoch. Fehlende Konten legt die App dabei selbst an.</p>
      </div>
      @if (!adding()) {
        <button matButton type="button" (click)="startAdd()" data-testid="add-account">
          <mat-icon>add</mat-icon> <ng-container i18n="@@accounts.add">Konto von Hand anlegen</ng-container>
        </button>
      }
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span>
        <button matIconButton type="button" (click)="error.set(null)" aria-label="Meldung schließen" i18n-aria-label="@@accounts.closeError"><mat-icon>close</mat-icon></button>
      </div>
    }

    @if (adding()) {
      <section class="card add" data-testid="add-card">
        <h2 i18n="@@accounts.addTitle">Neues Konto</h2>
        <ks-account-form [busy]="busy()" (saved)="create($event)" (cancelled)="adding.set(false)" />
      </section>
    }

    @if (!adding()) {
      <section class="card upload" data-testid="upload-card">
        <ks-batch-import [accounts]="accounts()" (changed)="reload()" />
      </section>
    }

    <div class="list">
      @for (account of accounts(); track account.id) {
        @let stats = statsOf(account.id);
        @let missing = missingOf(account);
        <section class="card account" data-testid="account" [attr.data-account]="account.name">
          <header>
            <span class="avatar"><mat-icon>{{ icon(account) }}</mat-icon></span>
            <div class="grow">
              <h2>{{ account.name }}@if (account.subAccount) { <span class="muted sub"> · {{ account.subAccount }}</span> }</h2>
              <span class="muted">{{ subtitle(account) }}</span>
            </div>
            @if (missing.length === 0 && editing() !== account.id) {
              <button matIconButton type="button" (click)="startEdit(account)" [attr.data-testid]="'edit-' + account.name" [attr.aria-label]="account.name + ' bearbeiten'"><mat-icon>edit</mat-icon></button>
            } @else if (editing() !== account.id) {
              <button matButton="outlined" type="button" (click)="startEdit(account)" [attr.data-testid]="'edit-' + account.name">
                <mat-icon>edit</mat-icon> <span [attr.data-testid]="'missing-' + account.name">{{ missingText(account, missing) }}</span>
              </button>
            }
          </header>

          @if (editing() === account.id) {
            <ks-account-form [account]="account" [busy]="busy()" (saved)="update(account, $event)" (cancelled)="editing.set(null)" />
          } @else {
            @if (account.identifier) {
              <p class="identifier"><span class="muted">{{ identifierLabel(account) }}:</span>&ngsp;<span class="mono" [attr.data-testid]="'identifier-' + account.name">{{ account.identifier }}</span></p>
            }

            @if (connectionOf(account.id)?.error; as problem) {
              <div class="banner error" role="alert" data-testid="connection-error"><mat-icon>sync_problem</mat-icon>
                <span class="grow"><ng-container i18n="@@accounts.syncFailed">Der letzte Abruf hat nicht geklappt:</ng-container>&ngsp;{{ problem }}</span>
              </div>
            } @else if (balanceOf(account.id); as balance) {
              <ks-live-balance [balance]="balance" [exchange]="providerLabel(account)" [futures]="access(account)?.key === 'bitget'" />
            }

            @if (ledgerOf(account.id); as ledger) {
              <ks-ledger-card [status]="ledger" [hasApi]="!!access(account)" />
            }
            @if (manualHint(account); as hint) {
              <p class="muted small manual" data-testid="manual-hint">{{ hint }}</p>
            }

            @if (stats && stats.transactions === 0) {
              <button matButton type="button" class="danger" (click)="remove(account)" [attr.data-testid]="'delete-' + account.name">
                <mat-icon>delete</mat-icon> <ng-container i18n="@@accounts.delete">Leeres Konto löschen</ng-container>
              </button>
            }
          }

          @if (access(account); as api) {
            @if (status(account.id); as s) {
              <details class="more" data-testid="api-connection">
                <summary>{{ s.configured ? 'Automatischer Abruf' : 'Buchungen automatisch abrufen (API)' }}</summary>
                @if (s.configured) {
                  <p data-testid="configured">
                    <ng-container i18n="@@accounts.connected">Verbunden</ng-container>
                    @if (s.accountType) { ({{ s.accountType === 'uta' ? 'Unified Trading Account' : 'klassisches Konto' }}) }.
                    <ng-container i18n="@@accounts.autoSync">Neue Buchungen kommen beim Start, beim Öffnen der App und einmal täglich von selbst.</ng-container>&ngsp;
                    @if (s.lastSyncAtUtc) {
                      <ng-container i18n="@@accounts.lastSync">Letzter Abgleich:</ng-container> {{ s.lastSyncAtUtc | date: 'dd.MM.yyyy HH:mm' }}.
                    }
                  </p>
                  @for (w of s.warnings; track w) {
                    <div class="banner warn" data-testid="key-warning"><mat-icon>warning</mat-icon><span class="grow">{{ w }}</span></div>
                  }
                  <div class="actions">
                    <button matButton="filled" type="button" [disabled]="busy()" (click)="sync(account, api)" data-testid="sync">
                      <mat-icon>sync</mat-icon> <ng-container i18n="@@accounts.sync">Jetzt abrufen</ng-container>
                    </button>
                    <button matButton type="button" [disabled]="busy()" (click)="removeKey(account, api)" data-testid="remove-key" i18n="@@accounts.removeKey">Key entfernen</button>
                  </div>
                } @else {
                  <ol class="steps muted">
                    @for (step of api.steps; track step) { <li>{{ step }}</li> }
                  </ol>
                  <form class="creds" (ngSubmit)="saveCredentials(account, api)" autocomplete="off">
                    <mat-form-field subscriptSizing="dynamic">
                      <mat-label i18n="@@accounts.apiKey">API-Key</mat-label>
                      <input matInput name="apiKey" [ngModel]="creds().apiKey" (ngModelChange)="setCred('apiKey', $event)" autocomplete="off" data-testid="api-key" />
                    </mat-form-field>
                    <mat-form-field subscriptSizing="dynamic">
                      <mat-label i18n="@@accounts.secret">Secret</mat-label>
                      <input matInput type="password" name="secret" [ngModel]="creds().secret" (ngModelChange)="setCred('secret', $event)" autocomplete="off" data-testid="secret" />
                    </mat-form-field>
                    @if (api.passphrase) {
                      <mat-form-field subscriptSizing="dynamic">
                        <mat-label i18n="@@accounts.passphrase">Passphrase</mat-label>
                        <input matInput type="password" name="passphrase" [ngModel]="creds().passphrase" (ngModelChange)="setCred('passphrase', $event)" autocomplete="off" data-testid="passphrase" />
                      </mat-form-field>
                    }
                    <button matButton="filled" type="submit" [disabled]="busy() || !credsComplete(api)" data-testid="save-key" i18n="@@accounts.saveKey">Speichern und abrufen</button>
                  </form>
                }
                @if (syncResults()[account.id]; as r) { <ks-sync-result [result]="r" [exchange]="providerLabel(account)" [limited]="api.key === 'bitget'" /> }
              </details>
            }
          }
        </section>
      }
    </div>

    @if (hasData()) {
      <div class="go"><a matButton="filled" routerLink="/meldung/neu" data-testid="to-crypto"><ng-container i18n="@@accounts.toCrypto">Weiter: Krypto prüfen</ng-container> <mat-icon iconPositionEnd>arrow_forward</mat-icon></a></div>
    }

    @if (holdings().length > 0) {
      <h2 class="section" i18n="@@holdings.title">Dein Bestand heute</h2>
      <p class="muted" i18n="@@holdings.lead">So viel besitzt du laut deinen Buchungen. Nach einem Jahr Haltedauer ist ein Verkauf steuerfrei.</p>
      @if (hasPrices()) {
        <p class="muted small" data-testid="price-note" i18n="@@holdings.priceNote">„Wert heute“ ist ein Richtwert zum aktuellen Kurs von Bitvavo. Für die Steuer verwendet die App ihn nicht.</p>
      }
      <section class="panel table-wrap holdings">
        <table class="data" data-testid="holdings">
          <thead>
            <tr>
              <th i18n="@@t.asset">Coin</th><th class="num" i18n="@@t.qty">Menge</th><th class="num" i18n="@@t.costBasis">Gekauft für</th>
              @if (hasPrices()) { <th class="num" i18n="@@t.valueNow">Wert heute</th> }
              <th i18n="@@t.freeFrom">Steuerfrei verkaufbar</th>
            </tr>
          </thead>
          <tbody>
            @for (h of holdings(); track $index) {
              <tr>
                <td><strong>{{ h.asset }}</strong><br /><span class="muted small">{{ h.account }}</span></td><td class="num" data-label="Menge">{{ h.quantity | number: '1.0-8' }}</td>
                <td class="num" data-label="Gekauft für">{{ h.costEur | number: '1.2-2' }} €</td>
                @if (hasPrices()) {
                  <td class="num" data-label="Wert heute" data-testid="value-now">@if (valueOf(h); as v) { {{ v | number: '1.2-2' }} € } @else { <span class="muted" i18n="@@holdings.noPrice">kein Kurs</span> }</td>
                }
                <td class="free" data-label="Steuerfrei verkaufbar">{{ freeText(h) }}</td>
              </tr>
            }
          </tbody>
        </table>
      </section>
    }
  `,
  styles: `
    .page-head { display: flex; flex-wrap: wrap; gap: 16px; align-items: flex-start; }
    .page-head .grow { flex: 1 1 360px; }
    .page-head p { max-width: 640px; }
    .list { display: grid; gap: 12px; }
    .card { border: 1px solid var(--mat-sys-outline-variant); border-radius: 16px; padding: 16px 20px; background: var(--mat-sys-surface-container-low); }
    .card.add { margin-bottom: 16px; border-color: var(--mat-sys-primary); }
    .card.add h2 { font: var(--mat-sys-title-medium); margin: 0 0 12px; }
    .card.upload { margin: 0 0 16px; }
    header { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
    header .grow { flex: 1 1 160px; min-width: 0; }
    header h2 { font: var(--mat-sys-title-medium); margin: 0; }
    .sub { font: var(--mat-sys-body-medium); }
    .avatar {
      display: grid; place-items: center; width: 40px; height: 40px; border-radius: 12px; flex: none;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container);
    }
    .identifier { margin: 12px 0 0; font: var(--mat-sys-body-medium); overflow-wrap: anywhere; }
    .mono { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 0.95em; }
    .manual { margin: 8px 0 0; }
    .account > .banner { margin: 12px 0 0; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; margin-top: 8px; }
    .steps { margin: 0 0 12px; padding-left: 20px; display: grid; gap: 4px; }
    .creds { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; align-items: center; }
    .more .banner { margin: 8px 0; }
    .go { display: flex; justify-content: flex-end; margin-top: 16px; }
    .small { font: var(--mat-sys-body-small); }
    .free { white-space: normal; }
    @media (max-width: 600px) {
      .holdings thead { display: none; }
      .holdings tr { display: grid; grid-template-columns: 1fr 1fr; gap: 6px 12px; padding: 10px 0; border-bottom: 1px solid var(--mat-sys-outline-variant); }
      .holdings td { border: 0; padding: 0; text-align: left; }
      .holdings td::before { content: attr(data-label); display: block; font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    }
    .section { font: var(--mat-sys-title-large); margin: 32px 0 4px; }
  `,
})
export class AccountsPage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  private readonly connections = inject(ConnectionStore);

  protected readonly accounts = signal<Account[]>([]);
  protected readonly loaded = signal(false);
  protected readonly holdings = signal<Holding[]>([]);
  protected readonly statuses = signal<Record<string, ConnectionStatus>>({});
  protected readonly syncResults = signal<Record<string, ExchangeSyncResult>>({});
  protected readonly creds = signal({ apiKey: '', secret: '', passphrase: '' });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly adding = signal(false);
  protected readonly editing = signal<string | null>(null);
  protected readonly ledger = signal<Map<string, AccountLedgerStatus>>(new Map());

  private readonly balances = signal<Balances | null>(null);
  protected readonly hasPrices = computed(() => !!this.balances()?.pricesAtUtc);

  private readonly stats = computed(() => new Map((this.store.overview()?.accountStats ?? []).map((s) => [s.id, s])));
  protected readonly hasData = computed(() => (this.store.overview()?.transactions ?? 0) > 0);

  constructor() {
    this.loadAccounts();
    this.loadHoldings();
    this.loadLedger();
    this.loadBalances();
    // Der automatische Abruf ist fertig: neue Buchungen und Kontostände anzeigen.
    let seen = this.connections.finished();
    effect(() => {
      const finished = this.connections.finished();
      if (finished === seen) return;
      seen = finished;
      untracked(() => {
        this.statuses.set({});
        this.reload();
      });
    });
  }

  protected connectionOf(id: string): Connection | undefined {
    return this.connections.of(id);
  }

  protected balanceOf(id: string): AccountBalance | undefined {
    return this.balances()?.accounts.find((b) => b.accountId === id);
  }

  /** Ungefährer Wert zum aktuellen Kurs; ohne Kurs kein Wert statt 0. */
  protected valueOf(h: Holding): number | null {
    const price = this.balances()?.eurPrices[h.asset.toUpperCase()];
    return price ? price * h.quantity : null;
  }

  /** Kontostände sind eine Zugabe: Fällt die Abfrage aus, bleibt die Seite ohne Fehlermeldung benutzbar. */
  private loadBalances(): void {
    this.api.balances().subscribe({ next: (b) => this.balances.set(b), error: () => undefined });
  }

  protected ledgerOf(id: string): AccountLedgerStatus | undefined {
    return this.ledger().get(id);
  }

  private loadLedger(): void {
    this.api.ledger().subscribe({
      next: (all) => this.ledger.set(new Map(all.map((l) => [l.accountId, l]))),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected statsOf(id: string): AccountStats | undefined {
    return this.stats().get(id);
  }

  /** „UID ergänzen“: eine einzige Stelle nennt, was fehlt, und führt gleich ins Formular. */
  protected missingText(account: Account, missing: string[]): string {
    return `${missing.map((m) => (m === 'Kennung' ? this.identifierLabel(account) : m)).join(' und ')} ergänzen`;
  }

  /** Ab wann ein Verkauf steuerfrei ist; bei mehreren Käufen gilt das Datum nur für den ältesten Teil. */
  protected freeText(h: Holding): string {
    const from = new Date(h.nextTaxFreeFrom);
    const date = from.toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' });
    if (from.getTime() <= Date.now()) return h.lots === 1 ? 'jetzt' : 'ein Teil schon jetzt';
    return h.lots === 1 ? `ab ${date}` : `ein Teil ab ${date}`;
  }

  protected missingOf(account: Account): string[] {
    return missingInfo(account);
  }

  protected icon(account: Account): string {
    return typeIcon(account.type);
  }

  /** „Börse · Seychellen“; der Anbieter steht nur dabei, wenn er nicht schon im Namen oder in der Art steckt. */
  protected subtitle(account: Account): string {
    const type = typeLabel(account.type);
    const platform = platformLabel(account.platform);
    const known = `${type} ${account.name}`.toLowerCase().includes(platform.toLowerCase());
    return [type, known ? null : platform, countryName(account.country)].filter((p) => !!p).join(' · ');
  }

  protected identifierLabel(account: Account): string {
    return providerOf(account.platform, account.type).identifierLabel;
  }

  protected access(account: Account): ApiAccess | undefined {
    return apiOf(account.platform);
  }

  protected providerLabel(account: Account): string {
    return platformLabel(account.platform);
  }

  protected manualHint(account: Account): string | undefined {
    return providerOf(account.platform, account.type).manualHint;
  }

  protected status(id: string): ConnectionStatus | undefined {
    return this.statuses()[id];
  }

  protected startAdd(): void {
    this.editing.set(null);
    this.adding.set(true);
  }

  protected startEdit(account: Account): void {
    this.adding.set(false);
    this.editing.set(account.id);
  }

  private loadAccounts(): void {
    this.api.listAccounts().subscribe({
      next: (accounts) => {
        this.accounts.set(accounts);
        this.loaded.set(true);
        accounts.filter((a) => this.access(a) && !this.statuses()[a.id]).forEach((a) => this.loadStatus(a, this.access(a)!));
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  /** Nach Änderungen Konten, Datenbestand, Bestand und Übersicht (Kennzahlen, Navigation) neu laden. */
  protected reload(): void {
    this.loadAccounts();
    this.loadLedger();
    this.loadHoldings();
    this.loadBalances();
    this.store.refresh();
  }

  protected create(v: AccountFormValue): void {
    this.busy.set(true);
    this.error.set(null);
    this.api
      .createAccount({ name: v.name, type: v.type, platform: v.platform, country: v.country || null, subAccount: v.subAccount || null, identifier: v.identifier || null })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.adding.set(false);
          this.reload();
        },
        error: (e: unknown) => {
          this.busy.set(false);
          this.error.set(errorMessage(e));
        },
      });
  }

  protected update(account: Account, v: AccountFormValue): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.updateAccount(account.id, { name: v.name, type: v.type, country: v.country, subAccount: v.subAccount, identifier: v.identifier }).subscribe({
      next: () => {
        this.busy.set(false);
        this.editing.set(null);
        this.reload();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  /** Nur leere Konten lassen sich löschen; sonst erklärt die API, warum nicht. */
  protected remove(account: Account): void {
    if (!confirm(`Konto „${account.name}“ löschen?`)) return;
    this.error.set(null);
    this.api.deleteAccount(account.id).subscribe({
      next: () => this.reload(),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected credsComplete(api: ApiAccess): boolean {
    const c = this.creds();
    return !!(c.apiKey.trim() && c.secret.trim() && (!api.passphrase || c.passphrase.trim()));
  }

  protected setCred(field: 'apiKey' | 'secret' | 'passphrase', value: string): void {
    this.creds.update((c) => ({ ...c, [field]: value }));
  }

  private loadStatus(account: Account, api: ApiAccess): void {
    this.api.connectionStatus(account.id, api.key).subscribe({
      next: (s) => this.statuses.update((all) => ({ ...all, [account.id]: s })),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  private loadHoldings(): void {
    this.api.holdings().subscribe({
      next: (h) => this.holdings.set(h),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected saveCredentials(account: Account, api: ApiAccess): void {
    this.busy.set(true);
    this.error.set(null);
    const c = this.creds();
    const body = { apiKey: c.apiKey.trim(), secret: c.secret.trim(), ...(api.passphrase ? { passphrase: c.passphrase.trim() } : {}) };
    this.api.saveCredentials(account.id, api.key, body).subscribe({
      next: (s) => {
        // Geheimnisse sofort aus dem Formular entfernen; sie liegen nur noch verschlüsselt auf dem Server.
        this.creds.set({ apiKey: '', secret: '', passphrase: '' });
        this.statuses.update((all) => ({ ...all, [account.id]: s }));
        // Gleich die Buchungen holen; niemand soll dafür einen zweiten Knopf suchen müssen.
        this.sync(account, api);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected sync(account: Account, api: ApiAccess): void {
    this.busy.set(true);
    this.error.set(null);
    const done = () => {
      this.busy.set(false);
      this.loadStatus(account, api);
      this.connections.reload();
      this.reload();
    };
    this.api.syncAccount(account.id, api.key).subscribe({
      next: (result) => {
        this.syncResults.update((all) => ({ ...all, [account.id]: result }));
        done();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        done();
      },
    });
  }

  protected removeKey(account: Account, api: ApiAccess): void {
    if (!confirm('API-Key entfernen? Für den nächsten Abruf musst du ihn neu eintragen. Deine Buchungen bleiben erhalten.')) return;
    this.api.deleteCredentials(account.id, api.key).subscribe({
      next: () => {
        this.loadStatus(account, api);
        this.connections.reload();
        this.loadBalances();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
