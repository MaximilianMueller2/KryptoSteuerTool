import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../api/ks-api';
import { OverviewStore } from '../../api/overview-store';
import { AccountStats, AccountType, BitgetSyncResult } from '../../api/models';
import { FilingDraft } from '../filing-draft';
import { ImportPanel } from '../import-panel';

interface Preset {
  label: string;
  name: string;
  type: AccountType;
  platform: string;
  country: string | null;
}

const PRESETS: Preset[] = [
  { label: 'Trade Republic', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE' },
  { label: 'Bitget', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC' },
  { label: 'Bitvavo', name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL' },
];

const HELP: Record<string, string> = {
  traderepublic: 'In der App oder im Webzugang den Transaktionsexport als CSV herunterladen.',
  bitget: 'Den Transaktionsverlauf der USDT-M-Futures als CSV exportieren (bei begrenztem Zeitraum mehrere Dateien) oder unten per API synchronisieren.',
  bitvavo: 'Im Webzugang (nicht in der App): Profil → Transaktionsverlauf → Exportieren → CSV, am besten „Gesamter Verlauf“.',
};

/** Schritt 2: Alle Konten (Broker, Börsen, Wallets) mit ihren Daten für das Jahr; Import direkt am Konto. */
@Component({
  selector: 'ks-data-step',
  imports: [DatePipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, ImportPanel],
  template: `
    <p class="lead">
      <ng-container i18n="@@dataStep.lead">Lade für {{ draft.year() }} die Daten aller Konten hoch, auf denen du Krypto hattest. Die App verrechnet am Ende alles gemeinsam.</ng-container>
    </p>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    <div class="accounts">
      @for (a of accounts(); track a.id) {
        <section class="account" [attr.data-testid]="'account-' + a.name">
          <header>
            <mat-icon class="type">{{ a.type === 'Exchange' ? 'currency_bitcoin' : a.type === 'Wallet' ? 'wallet' : 'account_balance' }}</mat-icon>
            <div class="grow">
              <h3>{{ a.name }}</h3>
              <span class="muted">{{ a.transactions }} <ng-container i18n="@@dataStep.tx">Buchungen insgesamt</ng-container>
                @if (a.lastImportAtUtc) { · <ng-container i18n="@@dataStep.last">zuletzt importiert</ng-container> {{ a.lastImportAtUtc | date: 'dd.MM.yyyy' }} }</span>
            </div>
            @if (!a.identifier?.trim()) {
              <span class="chip warn" [attr.data-testid]="'complete-' + a.name" title="Eintragen in Schritt 5 „Zusatzangaben“ oder unter „Konten und Bestand“"
                i18n-title="@@dataStep.completeTitle"><mat-icon>badge</mat-icon> <ng-container i18n="@@dataStep.completeInfo">Kennung fehlt</ng-container></span>
            }
            @if (a.years.includes(draft.year())) {
              <span class="chip ok" data-testid="has-data"><mat-icon>check</mat-icon> <ng-container i18n="@@dataStep.has">Daten für {{ draft.year() }}</ng-container></span>
            } @else {
              <span class="chip warn" data-testid="no-data" i18n="@@dataStep.none">Keine Daten für {{ draft.year() }}</span>
            }
          </header>

          @if (open() === a.id) {
            @if (help(a); as h) { <p class="muted help">{{ h }}</p> }
            <ks-import-panel [accountId]="a.id" [accountName]="a.name" (changed)="refresh()" />
            @if (isBitget(a)) {
              <div class="sync">
                @if (bitgetConfigured()[a.id] === true) {
                  <button matButton="outlined" type="button" [disabled]="busy()" (click)="sync(a)" data-testid="sync">
                    <mat-icon>sync</mat-icon> <ng-container i18n="@@dataStep.sync">Per API synchronisieren</ng-container>
                  </button>
                  <span class="muted small" i18n="@@dataStep.syncHint">Holt neue Buchungen direkt von Bitget.</span>
                } @else if (bitgetConfigured()[a.id] === false) {
                  <span class="muted small" i18n="@@dataStep.noKey">Statt Dateien geht es auch automatisch per API:</span>
                  <a matButton routerLink="/konten" data-testid="sync-setup" i18n="@@dataStep.setupKey">API-Key unter „Konten und Bestand“ hinterlegen</a>
                }
              </div>
              @if (syncResult(); as r) {
                <div class="banner ok" data-testid="sync-result"><mat-icon>check_circle</mat-icon>
                  <span class="grow">{{ r.import.new }} <ng-container i18n="@@dataStep.synced">neue Buchungen per API.</ng-container></span>
                </div>
              }
            }
            <button matButton type="button" (click)="open.set(null)" i18n="@@dataStep.close">Schließen</button>
          } @else {
            <button matButton="tonal" type="button" (click)="openImport(a)" data-testid="open-import">
              <mat-icon>upload_file</mat-icon> <ng-container i18n="@@dataStep.import">Daten hinzufügen</ng-container>
            </button>
          }
        </section>
      }
    </div>

    <section class="add" data-testid="add">
      <h3 i18n="@@dataStep.addTitle">Konto hinzufügen</h3>
      <div class="row">
        @for (p of missingPresets(); track p.platform) {
          <button matButton="outlined" type="button" [disabled]="creating()" (click)="create(p)" [attr.data-testid]="'preset-' + p.platform">
            <mat-icon>add</mat-icon> {{ p.label }}
          </button>
        }
        <mat-form-field subscriptSizing="dynamic" class="other">
          <mat-label i18n="@@dataStep.otherName">Andere Börse oder Wallet</mat-label>
          <input matInput name="other" [ngModel]="otherName()" (ngModelChange)="otherName.set($event)" data-testid="other-name" />
        </mat-form-field>
        <button matButton="outlined" type="button" [disabled]="creating() || !otherName().trim()" (click)="createOther()" data-testid="create-other">
          <mat-icon>add</mat-icon> <ng-container i18n="@@dataStep.add">Anlegen</ng-container>
        </button>
      </div>
      @if (creating()) { <mat-progress-bar mode="indeterminate" /> }
    </section>

    @if (accounts().length > 0 && !anyData()) {
      <div class="banner warn" data-testid="nothing-for-year"><mat-icon>warning</mat-icon>
        <span class="grow" i18n="@@dataStep.nothing">Noch kein Konto hat Daten für {{ draft.year() }}. Ohne Importe bleibt die Meldung leer.</span>
      </div>
    }
  `,
  styles: `
    .lead { margin: 0 0 16px; }
    .accounts { display: grid; gap: 12px; }
    .account { padding: 16px 20px; border-radius: 16px; background: var(--mat-sys-surface-container-high); }
    .account header { display: flex; align-items: center; gap: 12px; margin-bottom: 12px; flex-wrap: wrap; }
    .account h3 { margin: 0; font: var(--mat-sys-title-medium); }
    .type { color: var(--mat-sys-primary); }
    .grow { flex: 1; }
    .chip { display: inline-flex; align-items: center; gap: 4px; padding: 4px 10px; border-radius: 999px; font: var(--mat-sys-label-medium); }
    .chip mat-icon { font-size: 16px; width: 16px; height: 16px; }
    .chip.ok { background: color-mix(in srgb, #2e7d32 25%, transparent); }
    .chip.warn { background: color-mix(in srgb, #f9a825 25%, transparent); }
    .help { margin: 0 0 12px; }
    .sync { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; margin: 12px 0; }
    .small { font: var(--mat-sys-body-small); }
    .add { margin-top: 20px; }
    .add h3 { font: var(--mat-sys-title-small); margin: 0 0 8px; }
    .other { min-width: 240px; }
    .banner { margin-top: 16px; }
  `,
})
export class DataStep {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  protected readonly draft = inject(FilingDraft);

  protected readonly accounts = computed<AccountStats[]>(() => this.store.overview()?.accountStats ?? []);
  protected readonly anyData = computed(() => this.accounts().some((a) => a.years.includes(this.draft.year())));
  protected readonly missingPresets = computed(() =>
    PRESETS.filter((p) => !this.accounts().some((a) => a.platform.toLowerCase() === p.platform.toLowerCase())),
  );
  protected readonly open = signal<string | null>(null);
  protected readonly creating = signal(false);
  protected readonly busy = signal(false);
  protected readonly otherName = signal('');
  protected readonly error = signal<string | null>(null);
  protected readonly syncResult = signal<BitgetSyncResult | null>(null);
  /** Ob für ein Bitget-Konto ein API-Key hinterlegt ist (nur dann gibt es den Sync-Knopf). */
  protected readonly bitgetConfigured = signal<Record<string, boolean>>({});

  protected openImport(a: { id: string; platform: string }): void {
    this.open.set(a.id);
    if (a.platform.toLowerCase() !== 'bitget') return;
    this.api.bitgetStatus(a.id).subscribe({
      next: (s) => this.bitgetConfigured.update((all) => ({ ...all, [a.id]: s.configured })),
      error: () => this.bitgetConfigured.update((all) => ({ ...all, [a.id]: false })),
    });
  }

  protected isBitget(a: AccountStats): boolean {
    return a.platform.toLowerCase() === 'bitget';
  }

  protected help(a: AccountStats): string | null {
    return HELP[a.platform.toLowerCase()] ?? null;
  }

  protected refresh(): void {
    this.store.refresh();
  }

  protected create(p: Preset): void {
    this.createAccount({ name: p.name, type: p.type, platform: p.platform, country: p.country });
  }

  protected createOther(): void {
    const name = this.otherName().trim();
    this.createAccount({ name, type: 'Wallet', platform: name, country: null });
  }

  private createAccount(request: { name: string; type: AccountType; platform: string; country: string | null }): void {
    // Gesperrt, solange die Anfrage läuft: ein Doppelklick legt kein zweites Konto an.
    if (this.creating()) return;
    this.creating.set(true);
    this.error.set(null);
    this.api.createAccount(request).subscribe({
      next: (account) => {
        this.creating.set(false);
        this.otherName.set('');
        this.openImport(account);
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.creating.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected sync(a: AccountStats): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.syncBitget(a.id).subscribe({
      next: (r) => {
        this.syncResult.set(r);
        this.busy.set(false);
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
