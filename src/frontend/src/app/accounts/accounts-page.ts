import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { Account, AccountLedgerStatus, AccountStats, BitgetStatus, BitgetSyncResult, Holding } from '../api/models';
import { AccountForm, AccountFormValue } from './account-form';
import { BatchImport } from './batch-import';
import { LedgerCard } from './ledger-card';
import { countryName, missingInfo, platformLabel, providerOf, typeIcon, typeLabel } from './account-catalog';

/**
 * Konten mit allen Angaben fürs Finanzamt (Name, Art, Anbieter, Land, Kennung), die Bitget-Anbindung und der heutige Bestand.
 * Wer hier zuerst seine Konten vollständig anlegt, muss in der Steuermeldung nur noch Daten hochladen.
 */
@Component({
  selector: 'ks-accounts-page',
  imports: [
    DatePipe, DecimalPipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, AccountForm, BatchImport, LedgerCard,
  ],
  template: `
    <div class="page-head">
      <div class="grow">
        <h1 i18n="@@accounts.title">Konten und Bestand</h1>
        <p i18n="@@accounts.lead">
          Lege hier alle Börsen, Broker und Wallets an, auf denen du Krypto hattest, mit den Angaben fürs Finanzamt. Danach musst du in der
          Steuermeldung nur noch die Daten hochladen.
        </p>
      </div>
      @if (!adding()) {
        <button matButton="filled" type="button" (click)="startAdd()" data-testid="add-account">
          <mat-icon>add</mat-icon> <ng-container i18n="@@accounts.add">Konto hinzufügen</ng-container>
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
        <h2><mat-icon>cloud_upload</mat-icon> <ng-container i18n="@@accounts.uploadTitle">Exporte hochladen</ng-container></h2>
        <p class="muted" i18n="@@accounts.uploadLead">
          Alte und neue Exporte, einzeln, als ZIP oder als ganzer Ordner. Die App ordnet jede Datei ihrem Broker zu, überspringt Buchungen,
          die schon gespeichert sind, und hängt nur neue an. So wächst je Konto ein vollständiger Datenbestand.
        </p>
        <ks-batch-import [accounts]="accounts()" (changed)="reload()" />
      </section>
    }

    @if (accounts().length > 0) {
      @if (incomplete() > 0) {
        <div class="banner warn" data-testid="incomplete"><mat-icon>assignment_late</mat-icon>
          <span class="grow" i18n="@@accounts.incomplete">
            {{ incomplete() }} {{ incomplete() === 1 ? 'Konto braucht' : 'Konten brauchen' }} noch Angaben. Mit Kennung und Land kann das Finanzamt jedes Konto dir zuordnen.
          </span>
        </div>
      } @else {
        <div class="banner ok" data-testid="complete"><mat-icon>verified</mat-icon>
          <span class="grow" i18n="@@accounts.complete">Alle Konten haben die Angaben fürs Finanzamt.</span>
          <a matButton routerLink="/meldung/neu" i18n="@@accounts.toFiling">Zur Steuermeldung</a>
        </div>
      }
    } @else if (loaded() && !adding()) {
      <section class="empty" data-testid="no-accounts">
        <mat-icon>account_balance_wallet</mat-icon>
        <h2 i18n="@@accounts.emptyTitle">Noch kein Konto</h2>
        <p class="muted" i18n="@@accounts.none">
          Lade oben einfach deine Exporte hoch, die Konten werden dabei automatisch angelegt. Oder lege deine Börsen und Broker selbst an,
          z. B. Trade Republic, Bitget oder Bitvavo. Wallets kannst du später ergänzen.
        </p>
        <button matButton="filled" type="button" (click)="startAdd()" i18n="@@accounts.addFirst">Erstes Konto anlegen</button>
      </section>
    }

    <div class="list">
      @for (account of accounts(); track account.id) {
        @let stats = statsOf(account.id);
        @let missing = missingOf(account);
        <section class="card account" [class.incomplete]="missing.length > 0" data-testid="account" [attr.data-account]="account.name">
          <header>
            <span class="avatar"><mat-icon>{{ icon(account) }}</mat-icon></span>
            <div class="grow">
              <h2>{{ account.name }}@if (account.subAccount) { <span class="muted sub"> · {{ account.subAccount }}</span> }</h2>
              <span class="muted">{{ subtitle(account) }}</span>
            </div>
            @if (missing.length === 0) {
              <span class="chip ok" [attr.data-testid]="'complete-' + account.name"><mat-icon>check_circle</mat-icon> <ng-container i18n="@@accounts.chipOk">Vollständig</ng-container></span>
            } @else {
              <span class="chip warn" [attr.data-testid]="'missing-' + account.name"><mat-icon>error</mat-icon> {{ missing.join(' und ') }} <ng-container i18n="@@accounts.chipMissing">fehlt</ng-container></span>
            }
          </header>

          @if (editing() === account.id) {
            <ks-account-form [account]="account" [busy]="busy()" (saved)="update(account, $event)" (cancelled)="editing.set(null)" />
          } @else {
            <dl class="facts">
              <div>
                <dt>{{ identifierLabel(account) }}</dt>
                <dd [attr.data-testid]="'identifier-' + account.name">
                  @if (account.identifier) { <span class="mono">{{ account.identifier }}</span> }
                  @else { <span class="missing" i18n="@@accounts.notSet">nicht eingetragen</span> }
                </dd>
              </div>
            </dl>

            @if (ledgerOf(account.id); as ledger) {
              <ks-ledger-card [status]="ledger" [hasApi]="isBitget(account)" />
            }

            <div class="actions">
              <button matButton="tonal" type="button" (click)="startEdit(account)" [attr.data-testid]="'edit-' + account.name">
                <mat-icon>edit</mat-icon>
                @if (missing.length > 0) { <ng-container i18n="@@accounts.complete2">Angaben ergänzen</ng-container> }
                @else { <ng-container i18n="@@accounts.edit">Bearbeiten</ng-container> }
              </button>
              @if (stats && stats.transactions === 0) {
                <button matButton type="button" class="danger" (click)="remove(account)" [attr.data-testid]="'delete-' + account.name">
                  <mat-icon>delete</mat-icon> <ng-container i18n="@@accounts.delete">Löschen</ng-container>
                </button>
              }
            </div>
          }

          @if (isBitget(account)) {
            <div class="api" data-testid="bitget-api">
              <h3><mat-icon>sync</mat-icon> <ng-container i18n="@@accounts.apiTitle">Automatische Anbindung (API)</ng-container></h3>
              @if (status(account.id); as s) {
                @if (s.configured) {
                  <p data-testid="configured">
                    <ng-container i18n="@@accounts.connected">Verbunden</ng-container>
                    ({{ s.accountType === 'uta' ? 'Unified Trading Account' : s.accountType === 'classic' ? 'klassisches Konto' : '?' }}).
                    @if (s.lastSyncAtUtc) {
                      <ng-container i18n="@@accounts.lastSync">Letzter Abgleich:</ng-container> {{ s.lastSyncAtUtc | date: 'dd.MM.yyyy HH:mm' }}.
                    }
                  </p>
                  @for (w of s.warnings; track w) {
                    <div class="banner warn" data-testid="key-warning"><mat-icon>warning</mat-icon><span class="grow">{{ w }}</span></div>
                  }
                  <div class="actions">
                    <button matButton="filled" type="button" [disabled]="busy()" (click)="sync(account)" data-testid="sync">
                      <mat-icon>sync</mat-icon> <ng-container i18n="@@accounts.sync">Jetzt synchronisieren</ng-container>
                    </button>
                    <button matButton type="button" [disabled]="busy()" (click)="removeKey(account)" data-testid="remove-key" i18n="@@accounts.removeKey">Key entfernen</button>
                  </div>
                } @else {
                  <ol class="steps muted">
                    <li i18n="@@accounts.step1">In Bitget unter API-Verwaltung einen neuen API-Key anlegen und <strong>nur Leserechte</strong> anhaken.</li>
                    <li i18n="@@accounts.step2">Die Passphrase legst du dabei selbst fest; notiere sie.</li>
                    <li i18n="@@accounts.step3">Key, Secret und Passphrase hier eintragen. Sie werden verschlüsselt gespeichert und nie wieder angezeigt; die UID wird als Kennung übernommen.</li>
                  </ol>
                  <form class="creds" (ngSubmit)="saveCredentials(account)" autocomplete="off">
                    <mat-form-field subscriptSizing="dynamic">
                      <mat-label i18n="@@accounts.apiKey">API-Key</mat-label>
                      <input matInput name="apiKey" [ngModel]="creds().apiKey" (ngModelChange)="setCred('apiKey', $event)" autocomplete="off" data-testid="api-key" />
                    </mat-form-field>
                    <mat-form-field subscriptSizing="dynamic">
                      <mat-label i18n="@@accounts.secret">Secret</mat-label>
                      <input matInput type="password" name="secret" [ngModel]="creds().secret" (ngModelChange)="setCred('secret', $event)" autocomplete="off" data-testid="secret" />
                    </mat-form-field>
                    <mat-form-field subscriptSizing="dynamic">
                      <mat-label i18n="@@accounts.passphrase">Passphrase</mat-label>
                      <input matInput type="password" name="passphrase" [ngModel]="creds().passphrase" (ngModelChange)="setCred('passphrase', $event)" autocomplete="off" data-testid="passphrase" />
                    </mat-form-field>
                    <button matButton="filled" type="submit" [disabled]="busy() || !credsComplete()" data-testid="save-key" i18n="@@accounts.saveKey">Key speichern und prüfen</button>
                  </form>
                }
              }

              @if (syncResults()[account.id]; as r) {
                <div class="result" data-testid="sync-result">
                  <p class="note-ok">
                    {{ r.import.new }} <ng-container i18n="@@accounts.newTx">neue Buchungen</ng-container>,
                    {{ r.import.duplicates }} <ng-container i18n="@@accounts.dups">bereits vorhanden</ng-container>,
                    {{ r.import.needsReview }} <ng-container i18n="@@accounts.review">zur Prüfung</ng-container>.
                  </p>
                  @for (w of r.warnings; track w) { <p class="note-warn">{{ w }}</p> }
                  @if (r.failedSections.length > 0) {
                    <p class="note-warn" data-testid="failed-sections">
                      <ng-container i18n="@@accounts.failed">Nicht abrufbar:</ng-container> {{ r.failedSections.join(', ') }}
                    </p>
                  }
                  @if (r.balanceCheckSkipped) { <p class="muted">{{ r.balanceCheckSkipped }}</p> }
                  @if (r.balanceMismatches.length > 0) {
                    <p class="note-warn" i18n="@@accounts.mismatch">Saldo weicht ab (Börse gegenüber Buchungen):</p>
                    <ul data-testid="mismatches">
                      @for (m of r.balanceMismatches; track m.symbol) {
                        <li>{{ m.symbol }}: {{ m.exchangeBalance | number: '1.0-8' }} / {{ m.computedHolding | number: '1.0-8' }} (Δ {{ m.difference | number: '1.0-8' }})</li>
                      }
                    </ul>
                  } @else if (!r.balanceCheckSkipped) {
                    <p class="note-ok" i18n="@@accounts.balanced">Salden stimmen mit den Buchungen überein.</p>
                  }
                </div>
              }
            </div>
          }
        </section>
      }
    </div>

    <h2 class="section" i18n="@@holdings.title">Bestand heute</h2>
    <p class="muted" i18n="@@holdings.lead">Was du laut deinen Buchungen heute besitzt, mit Kaufkosten und dem Datum, ab dem ein Verkauf steuerfrei ist.</p>
    @if (holdings().length === 0) {
      <p i18n="@@holdings.empty">Kein Bestand aus den importierten Buchungen.</p>
    } @else {
      <div class="table-wrap">
        <table class="data" data-testid="holdings">
          <thead>
            <tr>
              <th i18n="@@t.account">Konto</th><th i18n="@@t.asset">Asset</th><th class="num" i18n="@@t.qty">Menge</th>
              <th class="num" i18n="@@t.costBasis">Kosten €</th><th class="num" i18n="@@t.lots">Lots</th>
              <th i18n="@@t.oldest">Ältester Kauf</th><th i18n="@@t.freeFrom">Frühestens steuerfrei ab</th>
            </tr>
          </thead>
          <tbody>
            @for (h of holdings(); track $index) {
              <tr>
                <td>{{ h.account }}</td><td>{{ h.asset }}</td><td class="num">{{ h.quantity | number: '1.0-8' }}</td>
                <td class="num">{{ h.costEur | number: '1.2-2' }}</td><td class="num">{{ h.lots }}</td>
                <td>{{ h.oldestAcquired | date: 'dd.MM.yyyy' }}</td><td>{{ h.nextTaxFreeFrom | date: 'dd.MM.yyyy' }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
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
    .card.upload h2 { display: flex; align-items: center; gap: 8px; font: var(--mat-sys-title-medium); margin: 0 0 4px; }
    .card.upload h2 mat-icon { color: var(--mat-sys-primary); }
    .card.upload > p { margin: 0 0 12px; max-width: 720px; }
    .account.incomplete { border-left: 4px solid #f9a825; }
    header { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
    header h2 { font: var(--mat-sys-title-medium); margin: 0; }
    .sub { font: var(--mat-sys-body-medium); }
    .avatar {
      display: grid; place-items: center; width: 40px; height: 40px; border-radius: 12px; flex: none;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container);
    }
    .chip { display: inline-flex; align-items: center; gap: 4px; padding: 4px 10px; border-radius: 999px; font: var(--mat-sys-label-medium); }
    .chip mat-icon { font-size: 16px; width: 16px; height: 16px; }
    .chip.ok { background: color-mix(in srgb, #2e7d32 18%, transparent); }
    .chip.ok mat-icon { color: #66bb6a; }
    .chip.warn { background: color-mix(in srgb, #f9a825 22%, transparent); }
    .chip.warn mat-icon { color: #f9a825; }
    .facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 8px 24px; margin: 16px 0 8px; }
    .facts dt { font: var(--mat-sys-label-medium); color: var(--mat-sys-on-surface-variant); }
    .facts dd { margin: 2px 0 0; overflow-wrap: anywhere; }
    .mono { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 0.95em; }
    .missing { color: #f9a825; font-weight: 500; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; margin-top: 8px; }
    .danger { --mat-button-text-label-text-color: var(--mat-sys-error); --mat-button-text-state-layer-color: var(--mat-sys-error); color: var(--mat-sys-error); }
    .api { margin-top: 16px; padding-top: 12px; border-top: 1px solid var(--mat-sys-outline-variant); }
    .api h3 { display: flex; align-items: center; gap: 8px; font: var(--mat-sys-title-small); margin: 0 0 8px; }
    .api h3 mat-icon { font-size: 20px; width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .api .banner { margin: 8px 0; }
    .steps { margin: 0 0 12px; padding-left: 20px; display: grid; gap: 4px; }
    .creds { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; align-items: center; }
    .result { margin-top: 12px; }
    .empty { text-align: center; padding: 40px 16px; border-radius: 16px; background: var(--mat-sys-surface-container); }
    .empty mat-icon { font-size: 40px; width: 40px; height: 40px; color: var(--mat-sys-primary); }
    .empty h2 { font: var(--mat-sys-title-large); margin: 8px 0 4px; }
    .empty p { max-width: 480px; margin: 0 auto 16px; }
    .section { font: var(--mat-sys-title-large); margin: 32px 0 4px; }
    .note-warn { color: var(--mat-sys-tertiary); }
    .note-ok { color: var(--mat-sys-primary); }
  `,
})
export class AccountsPage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);

  protected readonly accounts = signal<Account[]>([]);
  protected readonly loaded = signal(false);
  protected readonly holdings = signal<Holding[]>([]);
  protected readonly statuses = signal<Record<string, BitgetStatus>>({});
  protected readonly syncResults = signal<Record<string, BitgetSyncResult>>({});
  protected readonly creds = signal({ apiKey: '', secret: '', passphrase: '' });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly adding = signal(false);
  protected readonly editing = signal<string | null>(null);
  protected readonly ledger = signal<Map<string, AccountLedgerStatus>>(new Map());

  private readonly stats = computed(() => new Map((this.store.overview()?.accountStats ?? []).map((s) => [s.id, s])));
  protected readonly incomplete = computed(() => this.accounts().filter((a) => missingInfo(a).length > 0).length);

  constructor() {
    this.loadAccounts();
    this.loadHoldings();
    this.loadLedger();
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

  protected missingOf(account: Account): string[] {
    return missingInfo(account);
  }

  protected icon(account: Account): string {
    return typeIcon(account.type);
  }

  /** „Börse · Bitget · Seychellen“; die Plattform entfällt, wenn sie nur die Art wiederholt (Wallet · Wallet). */
  protected subtitle(account: Account): string {
    const type = typeLabel(account.type);
    const platform = platformLabel(account.platform);
    return [type, platform.toLowerCase() === type.toLowerCase() ? null : platform, countryName(account.country)].filter((p) => !!p).join(' · ');
  }

  protected identifierLabel(account: Account): string {
    return providerOf(account.platform, account.type).identifierLabel;
  }

  protected isBitget(account: Account): boolean {
    return account.platform.toLowerCase() === 'bitget';
  }

  protected status(id: string): BitgetStatus | undefined {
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
        accounts.filter((a) => this.isBitget(a) && !this.statuses()[a.id]).forEach((a) => this.loadStatus(a.id));
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  /** Nach Änderungen Konten, Datenbestand, Bestand und Übersicht (Kennzahlen, Navigation) neu laden. */
  protected reload(): void {
    this.loadAccounts();
    this.loadLedger();
    this.loadHoldings();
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

  protected credsComplete(): boolean {
    const c = this.creds();
    return !!(c.apiKey.trim() && c.secret.trim() && c.passphrase.trim());
  }

  protected setCred(field: 'apiKey' | 'secret' | 'passphrase', value: string): void {
    this.creds.update((c) => ({ ...c, [field]: value }));
  }

  private loadStatus(id: string): void {
    this.api.bitgetStatus(id).subscribe({
      next: (s) => this.statuses.update((all) => ({ ...all, [id]: s })),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  private loadHoldings(): void {
    this.api.holdings().subscribe({
      next: (h) => this.holdings.set(h),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected saveCredentials(account: Account): void {
    this.busy.set(true);
    this.error.set(null);
    const c = this.creds();
    this.api.saveBitgetCredentials(account.id, { apiKey: c.apiKey.trim(), secret: c.secret.trim(), passphrase: c.passphrase.trim() }).subscribe({
      next: (s) => {
        // Geheimnisse sofort aus dem Formular entfernen; sie liegen nur noch verschlüsselt auf dem Server.
        this.creds.set({ apiKey: '', secret: '', passphrase: '' });
        this.statuses.update((all) => ({ ...all, [account.id]: s }));
        this.busy.set(false);
        // Die Bitget-UID kann jetzt als Kennung eingetragen sein.
        this.reload();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected sync(account: Account): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.syncBitget(account.id).subscribe({
      next: (result) => {
        this.syncResults.update((all) => ({ ...all, [account.id]: result }));
        this.loadStatus(account.id);
        this.reload();
        this.busy.set(false);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  protected removeKey(account: Account): void {
    this.api.deleteBitgetCredentials(account.id).subscribe({
      next: () => this.loadStatus(account.id),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
