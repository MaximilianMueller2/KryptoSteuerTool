import { Component, OnInit, computed, input, output, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Account, AccountType } from '../../../core/api/models';
import { secretIn, secretWarning } from '../../../core/wallet-secret';
import { ACCOUNT_TYPES, COUNTRIES, Provider, countryName, knownProvider, platformLabel, providerOf } from '../account-catalog';
import { ProviderGuide } from '../provider-guide/provider-guide';
import { ProviderLogo } from '../provider-logo/provider-logo';
import { ProviderSearch } from '../provider-search/provider-search';

/** Werte des Formulars; leere Zeichenketten bedeuten „nicht angegeben“. */
export interface AccountFormValue {
  name: string;
  type: AccountType;
  platform: string;
  country: string;
  identifier: string;
  subAccount: string;
}

/** Gewählter Anbieter; beim selbst eingetragenen fehlt die Art, bis der Nutzer sie wählt. */
interface Choice {
  name: string;
  provider?: Provider;
  type?: AccountType;
}

/**
 * Formular für ein Konto mit allen Angaben fürs Finanzamt. Beim Anlegen sucht man den Anbieter; Art, Plattform und Land folgen daraus,
 * daneben steht die Anleitung für Kennung, Datei und API. Beim Bearbeiten ist die Plattform fest (Importe und Abruf hängen an ihr).
 */
@Component({
  selector: 'ks-account-form',
  imports: [
    NgTemplateOutlet, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, ProviderGuide, ProviderLogo, ProviderSearch,
  ],
  templateUrl: './account-form.html',
  styleUrl: './account-form.scss',
})
export class AccountForm implements OnInit {
  /** Zu bearbeitendes Konto; ohne Konto legt das Formular ein neues an. */
  readonly account = input<Account | null>(null);
  /** Vorausgewählter Anbieter beim Anlegen. */
  readonly preset = input<string | null>(null);
  /** Gesucht wird nur nach Anbietern dieser Art. */
  readonly only = input<AccountType | null>(null);
  readonly busy = input(false);
  readonly saved = output<AccountFormValue>();
  readonly cancelled = output<void>();

  protected readonly types = ACCOUNT_TYPES;
  protected readonly choice = signal<Choice | null>(null);
  private readonly edits = signal<Partial<AccountFormValue>>({});

  protected readonly value = computed<AccountFormValue>(() => {
    const a = this.account();
    const c = this.choice();
    const base: AccountFormValue = a
      ? { name: a.name, type: a.type, platform: a.platform, country: a.country ?? '', identifier: a.identifier ?? '', subAccount: a.subAccount ?? '' }
      : { name: c?.name ?? '', type: c?.type ?? 'Exchange', platform: c?.provider?.platform ?? c?.name ?? '', country: c?.provider?.country ?? '', identifier: '', subAccount: '' };
    return { ...base, ...this.edits() };
  });

  protected readonly platformName = computed(() => platformLabel(this.value().platform, this.value().type));
  protected readonly provider = computed(() => providerOf(this.value().platform, this.value().type));
  protected readonly typeInfo = computed(() => ACCOUNT_TYPES.find((t) => t.value === this.value().type)!);
  /** „Börse · Österreich“ als Ergebnis der Auswahl. */
  protected readonly summary = computed(() => [this.typeInfo().label, countryName(this.value().country)].filter((p) => !!p).join(' · '));
  /** Das Land fragt das Formular nur dann offen ab, wenn es nicht schon feststeht und das Finanzamt es wissen will. */
  protected readonly askCountry = computed(() => !!this.account() || (!this.choice()?.provider?.country && !['Wallet', 'Bank'].includes(this.value().type)));

  /** Länderliste plus ein vorhandenes Land, das nicht in der Liste steht. */
  protected readonly countries = computed(() => {
    const current = this.value().country.toUpperCase();
    return current && !COUNTRIES.some((c) => c.code === current) ? [...COUNTRIES, { code: current, name: current }] : COUNTRIES;
  });

  protected readonly bank = computed(() => this.value().type === 'Bank');

  /** Geheimes gehört auch in dieses Feld nicht; gespeichert wird dann nichts. */
  protected readonly secretText = computed(() => {
    const secret = secretIn(this.value().identifier);
    return secret && secretWarning(secret);
  });
  protected readonly valid = computed(() => !!this.value().name.trim() && !this.secretText());

  ngOnInit(): void {
    const provider = knownProvider(this.preset() ?? '');
    if (provider) this.choose(provider);
  }

  protected choose(provider: Provider): void {
    this.edits.set({});
    this.choice.set({ name: provider.name, provider, type: provider.type });
  }

  protected chooseCustom(name: string): void {
    this.edits.set({});
    this.choice.set({ name });
  }

  protected chooseType(type: AccountType): void {
    this.choice.update((c) => (c ? { ...c, type } : c));
  }

  protected set<K extends keyof AccountFormValue>(field: K, value: AccountFormValue[K]): void {
    this.edits.update((e) => ({ ...e, [field]: value }));
  }

  protected submit(): void {
    if (!this.valid() || this.busy()) return;
    const v = this.value();
    this.saved.emit({ ...v, name: v.name.trim(), platform: v.platform.trim() || v.name.trim(), identifier: v.identifier.trim(), subAccount: v.subAccount.trim() });
  }
}
