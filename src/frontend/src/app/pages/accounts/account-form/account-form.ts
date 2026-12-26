import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Account, AccountType } from '../../../core/api/models';
import { ACCOUNT_TYPES, COUNTRIES, GENERIC, PROVIDERS, Provider, platformLabel, providerOf } from '../account-catalog';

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
  templateUrl: './account-form.html',
  styleUrl: './account-form.scss',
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

  /** Bekannte Anbieter haben eine feste Plattform; frei nur bei den allgemeinen Vorlagen beim Anlegen. */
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
