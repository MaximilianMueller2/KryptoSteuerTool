import { Component, computed, inject, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AccountStats } from '../../../core/api/models';
import { WealthView } from '../../../core/api/wealth-api';
import { formatEur } from '../../../core/charts/scales';
import { FreshnessStore } from '../../../core/freshness/freshness-store';
import { ago, freshAt, isLive } from '../../../core/freshness/stale-accounts';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { platformLabel, providerOf } from '../../accounts/account-catalog';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { Tile } from '../tile/tile';

/** So viele Konten stehen einzeln da, die wertvollsten zuerst. */
const MAX_ROWS = 6;

const bankState = (at: string | null | undefined) => (at ? `Stand ${ago((Date.now() - Date.parse(at)) / 86_400_000)}` : 'noch nicht verbunden');

/** Konten mit Wert und Stand: laufend verbunden, aus einem Export oder veraltet. */
@Component({ selector: 'ks-accounts-tile', imports: [MatIconModule, ProviderLogo, RouterLink, Tile], templateUrl: './accounts-tile.html', styleUrl: './accounts-tile.scss' })
export class AccountsTile {
  readonly accounts = input.required<AccountStats[]>();
  readonly wealth = input<WealthView | null>(null);
  private readonly freshness = inject(FreshnessStore);
  private readonly connections = inject(ConnectionStore);

  private readonly rows = computed(() => {
    const positions = this.wealth()?.groups.filter((g) => g.class !== 'Debt').flatMap((g) => g.positions) ?? [];
    const ledger = this.freshness.ledger();
    const stale = this.freshness.stale();
    return this.accounts().map((a) => {
      const values = positions.filter((p) => p.accountId === a.id && p.valueEur !== null).map((p) => p.valueEur!);
      const value = values.length ? values.reduce((s, v) => s + v, 0) : null;
      const status = ledger?.find((l) => l.accountId === a.id);
      const at = status && freshAt(status);
      const old = stale.some((s) => s.id === a.id);
      const connection = this.connections.of(a.id);
      const live = !!connection && isLive(connection) && !connection.error;
      return {
        id: a.id, name: a.name, provider: platformLabel(a.platform, a.type) || a.name, logo: providerOf(a.platform, a.type).logo, value, valueText: value === null ? '' : formatEur(value),
        tone: old ? 'warn' : live ? 'live' : 'file', state: live ? 'live' : a.type === 'Bank' || connection?.provider === 'wallet' ? bankState(connection?.lastSyncAtUtc) : a.transactions === 0 ? 'noch keine Daten' : at ? `Stand ${ago((Date.now() - Date.parse(at)) / 86_400_000)}` : '',
      };
    }).sort((a, b) => (b.value ?? -1) - (a.value ?? -1) || a.name.localeCompare(b.name));
  });
  protected readonly shown = computed(() => this.rows().slice(0, MAX_ROWS));
  protected readonly more = computed(() => this.rows().length - this.shown().length);
}
