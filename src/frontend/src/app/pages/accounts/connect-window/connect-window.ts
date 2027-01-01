import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { Account, AccountType } from '../../../core/api/models';
import { ChoiceOption, ChoicePicker } from '../../../core/choice/choice';
import { StepFrame } from '../../../core/steps/step-frame/step-frame';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { ACCOUNT_TYPES, Provider, knownProvider, platformLabel, providerOf } from '../account-catalog';
import { AccountForm, AccountFormValue, ProviderChoice } from '../account-form/account-form';
import { ProviderLogo } from '../provider-logo/provider-logo';
import { ProviderSearch } from '../provider-search/provider-search';
import { ApiWay } from './api-way/api-way';
import { BankWay } from './bank-way/bank-way';
import { FileWay } from './file-way/file-way';
import { ScalableWay } from './scalable-way/scalable-way';
import { WalletWay } from './wallet-way/wallet-way';
import { WAY_STEPS, WayId, automaticWay, waysOf } from './ways';

/** `account`: vorhandenes Konto, sonst entsteht ein neues. `part`: womit es losgeht. */
export interface ConnectData {
  account?: Account;
  part?: 'connect' | 'file' | 'edit';
  /** Name des Anbieters, z. B. vom Börsen-Finder; die Suche entfällt dann. */
  preset?: string | null;
  only?: AccountType | null;
  /** Konto, Verbindung oder Buchungen haben sich geändert: Die Seite dahinter lädt neu. */
  changed: (account: Account | null) => void;
}

type Phase = 'provider' | 'kind' | 'details' | 'way' | 'run' | 'edit';

/**
 * Das eine Fenster für alles rund um die Verbindung eines Kontos. Der Ablauf ist bei jedem Anbieter gleich: suchen, Angaben bestätigen, Weg
 * wählen, den Schritten folgen. Was die App selbst weiß, fragt sie nicht; gibt es nur einen Weg, entfällt die Wahl.
 */
@Component({
  selector: 'ks-connect-window',
  imports: [AccountForm, Alert, ApiWay, BankWay, ChoicePicker, FileWay, MatButtonModule, MatDialogModule, MatIconModule, ProviderLogo, ProviderSearch, RouterLink, ScalableWay, StepFrame, WalletWay],
  templateUrl: './connect-window.html',
  styleUrl: './connect-window.scss',
})
export class ConnectWindow {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);
  private readonly dialog = inject<MatDialogRef<ConnectWindow>>(MatDialogRef);
  protected readonly data = inject<ConnectData>(MAT_DIALOG_DATA);

  protected readonly account = signal<Account | null>(this.data.account ?? null);
  protected readonly choice = signal<ProviderChoice | null>(null);
  protected readonly phase = signal<Phase>('provider');
  /** Gewählter Weg; die Wahl davor ist erst einmal der automatische. */
  protected readonly way = signal<WayId>('file');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Ab dem ersten Wechsel springt der Blick zur Überschrift des neuen Schritts. */
  protected readonly moved = signal(false);

  protected readonly provider = computed<Provider | null>(() => {
    const a = this.account();
    const c = this.choice();
    return a ? providerOf(a.platform, a.type) : c ? (c.provider ?? providerOf(c.name, c.type)) : null;
  });
  /** Name des Anbieters für die Texte; beim Konto zählt sein Anbieter, nicht der selbst gewählte Name. */
  protected readonly name = computed(() => {
    const a = this.account();
    return a ? platformLabel(a.platform, a.type) || a.name : (this.choice()?.name ?? '');
  });
  protected readonly ways = computed<ChoiceOption<WayId>[]>(() => (this.provider() ? waysOf(this.provider()!, this.name()) : []));
  /** Nur die Anbieter ohne Eintrag fragt die App nach ihrer Art; alle anderen kennt sie. */
  protected readonly kinds: ChoiceOption<AccountType>[] = ACCOUNT_TYPES.map((t) => ({ id: t.value, label: t.label, text: t.explain, icon: t.icon }));

  private readonly unknown = computed(() => !!this.choice() && !this.choice()!.provider);
  private readonly path = computed<Phase[]>(() => [
    ...(this.data.account ? [] : (['provider', ...(this.unknown() ? ['kind'] : []), 'details'] as Phase[])),
    ...(this.ways().length > 1 ? (['way'] as Phase[]) : []),
  ]);
  /** Schritte vor dem eigentlichen Weg. */
  protected readonly before = computed(() => this.path().length);
  protected readonly step = computed(() => this.path().indexOf(this.phase()) + 1);
  /** Bei einer Bank hängt die Zahl davon ab, ob sie die erste ist; das zeigt sich erst beim Verbinden. Vorher steht dann nur, der wievielte Schritt es ist. */
  private readonly total = computed(() => (this.provider() && this.way() !== 'bank' ? this.before() + WAY_STEPS[this.way()] : 0));
  protected readonly note = computed(() => (this.total() ? '' : `Schritt ${this.step()}`));
  protected readonly steps = computed(() => this.total() || this.step() + 3);

  constructor() {
    const { account, part, preset } = this.data;
    if (account) {
      this.way.set((part === 'file' ? null : automaticWay(this.provider()!)) ?? 'file');
      this.phase.set(part === 'edit' ? 'edit' : this.connected() || part === 'file' || this.ways().length < 2 ? 'run' : 'way');
    } else if (preset) {
      const known = knownProvider(preset, this.data.only ?? undefined);
      if (known) this.pick(known);
      else this.custom(preset);
    }
  }

  private connected(): boolean {
    return !!this.account() && !!this.connections.of(this.account()!.id);
  }

  private go(phase: Phase): void {
    this.error.set(null);
    this.phase.set(phase);
    this.moved.set(true);
  }

  protected pick(provider: Provider): void {
    this.choice.set({ name: provider.name, provider, type: provider.type });
    this.way.set(automaticWay(provider) ?? 'file');
    this.go('details');
  }

  protected custom(name: string): void {
    const only = this.data.only;
    this.choice.set({ name, type: only ?? 'Exchange' });
    if (only) this.kind(only);
    else this.go('kind');
  }

  protected kind(type: AccountType): void {
    this.choice.update((c) => ({ name: c!.name, type }));
    this.way.set(automaticWay(this.provider()!) ?? 'file');
    this.go('details');
  }

  protected create(v: AccountFormValue): void {
    this.save(this.api.createAccount({ name: v.name, type: v.type, platform: v.platform, country: v.country || null, subAccount: v.subAccount || null, identifier: v.identifier || null }), (account) => {
      this.account.set(account);
      this.way.set(automaticWay(this.provider()!) ?? 'file');
      this.data.changed(account);
      this.go(this.ways().length > 1 ? 'way' : 'run');
    });
  }

  protected update(v: AccountFormValue): void {
    this.save(this.api.updateAccount(this.account()!.id, { name: v.name, type: v.type, country: v.country, subAccount: v.subAccount, identifier: v.identifier }), (account) => {
      this.data.changed(account);
      this.close();
    });
  }

  private save(request: ReturnType<KsApi['createAccount']>, next: (account: Account) => void): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (account) => {
        this.busy.set(false);
        next(account);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected run(): void {
    this.go('run');
  }

  protected toFile(): void {
    this.way.set('file');
    this.go('run');
  }

  /** Vom ersten Schritt eines Wegs zurück: zur Verbindung, wenn es schon eine gibt, sonst zur Wahl. */
  protected back(): void {
    if (this.connected()) {
      this.way.set(automaticWay(this.provider()!) ?? 'file');
      this.go('run');
    } else this.go('way');
  }

  protected changed(): void {
    this.data.changed(null);
  }

  /** Auch für die Taste Escape. */
  close(): void {
    this.dialog.close();
  }

  /** Aus den Angaben zurück zur Suche oder zur Art; beim Bearbeiten schließt das Fenster. */
  protected undo(): void {
    if (this.phase() === 'details' && this.unknown() && !this.data.only) this.go('kind');
    else if (this.phase() === 'edit') this.close();
    else {
      this.choice.set(null);
      this.go('provider');
    }
  }
}
