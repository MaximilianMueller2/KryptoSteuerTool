import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Account, AccountType } from '../api/models';
import { ACCOUNT_TYPES, COUNTRIES, GENERIC, PROVIDERS, Provider, platformLabel, providerOf } from './account-catalog';

/** Werte des Formulars; leere Zeichenketten bedeuten „nicht angegeben“. */
export interface AccountFormValue {
  name: string;
  type: AccountType;
  platform: string;
  country: string;
  identifier: string;
  subAccount: string;
}

/**
 * Formular für ein Konto mit allen Angaben fürs Finanzamt. Beim Anlegen füllt eine Anbieter-Vorlage Art, Plattform und Land vor
 * und erklärt, wo die Kennung steht; beim Bearbeiten ist die Plattform fest (Importe und Bitget-Anbindung hängen an ihr).
 */
@Component({
  selector: 'ks-account-form',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
  template: `
    <form (ngSubmit)="submit()" class="form" data-testid="account-form" autocomplete="off">
      @if (!account()) {
        <div class="providers" role="group" aria-label="Anbieter wählen" i18n-aria-label="@@accountForm.providers">
          @for (p of providers; track p.label) {
            <button type="button" class="provider" [class.selected]="provider()?.label === p.label" (click)="choose(p)"
              [attr.aria-pressed]="provider()?.label === p.label" [attr.data-testid]="'provider-' + p.label">
              <mat-icon>{{ p.type === 'Wallet' ? 'wallet' : p.type === 'Broker' ? 'account_balance' : 'currency_bitcoin' }}</mat-icon>
              <span>{{ p.label }}</span>
            </button>
          }
        </div>
      }

      @if (account() || provider()) {
        <div class="grid">
          <mat-form-field subscriptSizing="dynamic">
            <mat-label i18n="@@accountForm.name">Name des Kontos</mat-label>
            <input matInput name="name" required [ngModel]="value().name" (ngModelChange)="set('name', $event)" data-testid="form-name" />
            <mat-hint i18n="@@accountForm.nameHint">So erscheint das Konto im Steuerreport.</mat-hint>
          </mat-form-field>
          <mat-form-field subscriptSizing="dynamic">
            <mat-label i18n="@@accountForm.type">Art</mat-label>
            <mat-select name="type" [ngModel]="value().type" (ngModelChange)="set('type', $event)" data-testid="form-type">
              @for (t of types; track t.value) { <mat-option [value]="t.value">{{ t.label }}</mat-option> }
            </mat-select>
          </mat-form-field>
          @if (platformEditable()) {
            <mat-form-field subscriptSizing="dynamic">
              <mat-label i18n="@@accountForm.platform">Anbieter</mat-label>
              <input matInput name="platform" [ngModel]="value().platform" (ngModelChange)="set('platform', $event)" data-testid="form-platform"
                placeholder="z. B. Kraken, Ledger, MetaMask" i18n-placeholder="@@accountForm.platformPlaceholder" />
            </mat-form-field>
          } @else {
            <mat-form-field subscriptSizing="dynamic">
              <mat-label i18n="@@accountForm.platform2">Anbieter</mat-label>
              <input matInput name="platformFixed" [ngModel]="platformName()" disabled />
            </mat-form-field>
          }
          <mat-form-field subscriptSizing="dynamic">
            <mat-label i18n="@@accountForm.country">Land des Anbieters</mat-label>
            <mat-select name="country" [ngModel]="value().country" (ngModelChange)="set('country', $event)" data-testid="form-country">
              <mat-option value="" i18n="@@accountForm.noCountry">– nicht angegeben –</mat-option>
              @for (c of countries(); track c.code) { <mat-option [value]="c.code">{{ c.name }}</mat-option> }
            </mat-select>
            <mat-hint i18n="@@accountForm.countryHint">Sitz der Börse oder des Brokers; bei eigenen Wallets leer lassen.</mat-hint>
          </mat-form-field>
          <mat-form-field class="wide" subscriptSizing="dynamic">
            <mat-label>{{ hintProvider().identifierLabel }}</mat-label>
            <input matInput name="identifier" [ngModel]="value().identifier" (ngModelChange)="set('identifier', $event)" data-testid="form-identifier" />
            <mat-hint>{{ hintProvider().identifierHint }}</mat-hint>
          </mat-form-field>
          <mat-form-field subscriptSizing="dynamic">
            <mat-label i18n="@@accountForm.sub">Unterkonto (optional)</mat-label>
            <input matInput name="subAccount" [ngModel]="value().subAccount" (ngModelChange)="set('subAccount', $event)" data-testid="form-sub"
              placeholder="z. B. Spot, Futures, Konto 2" i18n-placeholder="@@accountForm.subPlaceholder" />
          </mat-form-field>
        </div>

        <div class="actions">
          <button matButton="filled" type="submit" [disabled]="busy() || !valid()" data-testid="form-save">
            @if (account()) { <ng-container i18n="@@accountForm.saveChanges">Änderungen speichern</ng-container> }
            @else { <ng-container i18n="@@accountForm.create">Konto anlegen</ng-container> }
          </button>
          <button matButton type="button" (click)="cancelled.emit()" data-testid="form-cancel" i18n="@@accountForm.cancel">Abbrechen</button>
        </div>
      } @else {
        <div class="actions">
          <span class="muted" i18n="@@accountForm.choose">Wähle oben den Anbieter; Art, Land und Hinweise werden vorausgefüllt.</span>
          <button matButton type="button" (click)="cancelled.emit()" data-testid="form-cancel" i18n="@@accountForm.cancel2">Abbrechen</button>
        </div>
      }
    </form>
  `,
  styles: `
    .form { display: grid; gap: 16px; margin-top: 12px; }
    .providers { display: flex; flex-wrap: wrap; gap: 8px; }
    .provider {
      display: inline-flex; align-items: center; gap: 8px; padding: 10px 16px; border-radius: 12px; cursor: pointer;
      border: 1px solid var(--mat-sys-outline-variant); background: var(--mat-sys-surface-container-low); color: inherit;
      font: var(--mat-sys-label-large);
    }
    .provider:hover { background: var(--mat-sys-surface-container-high); }
    .provider.selected { border-color: var(--mat-sys-primary); background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .provider mat-icon { font-size: 20px; width: 20px; height: 20px; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 16px; align-items: start; }
    .grid .wide { grid-column: 1 / -1; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
  `,
})
export class AccountForm {
  /** Zu bearbeitendes Konto; ohne Konto legt das Formular ein neues an. */
  readonly account = input<Account | null>(null);
  readonly busy = input(false);
  readonly saved = output<AccountFormValue>();
  readonly cancelled = output<void>();

  protected readonly providers = [...PROVIDERS, ...GENERIC];
  protected readonly types = ACCOUNT_TYPES;
  protected readonly provider = signal<Provider | null>(null);
  private readonly edits = signal<Partial<AccountFormValue>>({});

  protected readonly value = computed<AccountFormValue>(() => {
    const a = this.account();
    const p = this.provider();
    const base: AccountFormValue = a
      ? { name: a.name, type: a.type, platform: a.platform, country: a.country ?? '', identifier: a.identifier ?? '', subAccount: a.subAccount ?? '' }
      : { name: p?.name ?? '', type: p?.type ?? 'Exchange', platform: p?.platform ?? '', country: p?.country ?? '', identifier: '', subAccount: '' };
    return { ...base, ...this.edits() };
  });

  /** Bekannte Anbieter haben eine feste Plattform; frei nur bei „Wallet“ und „Andere Börse“ beim Anlegen. */
  protected readonly platformEditable = computed(() => !this.account() && !PROVIDERS.some((p) => p.label === this.provider()?.label));
  protected readonly platformName = computed(() => platformLabel(this.value().platform));
  protected readonly hintProvider = computed(() => providerOf(this.value().platform, this.value().type));

  /** Länderliste plus ein vorhandenes Land, das nicht in der Liste steht. */
  protected readonly countries = computed(() => {
    const current = this.value().country.toUpperCase();
    return current && !COUNTRIES.some((c) => c.code === current) ? [...COUNTRIES, { code: current, name: current }] : COUNTRIES;
  });

  protected readonly valid = computed(() => !!this.value().name.trim());

  protected choose(p: Provider): void {
    this.provider.set(p);
    this.edits.set({});
  }

  protected set<K extends keyof AccountFormValue>(field: K, value: AccountFormValue[K]): void {
    this.edits.update((e) => ({ ...e, [field]: value }));
  }

  protected submit(): void {
    if (!this.valid() || this.busy()) return;
    const v = this.value();
    // Bei freien Konten ist der Name zugleich die Plattform, wenn keine angegeben wurde.
    this.saved.emit({ ...v, name: v.name.trim(), platform: (v.platform.trim() || v.name.trim()), identifier: v.identifier.trim(), subAccount: v.subAccount.trim() });
  }
}
