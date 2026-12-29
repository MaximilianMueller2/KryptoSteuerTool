import { Account, AccountLedgerStatus, AccountType, Connection } from '../../core/api/models';
import { WealthClass, WealthPosition, WealthView } from '../../core/api/wealth-api';
import { missingInfo } from './account-catalog';

export type CategoryId = 'banks' | 'brokers' | 'exchanges' | 'wallets' | 'property' | 'other';

interface CategoryInfo { id: CategoryId; label: string; icon: string; about: string; type?: AccountType; /** Unter „Vermögen“ selbst Eingetragenes, das zu keinem Konto gehört. */ classes: WealthClass[] }

/** Reihenfolge der Anzeige. */
const CATEGORIES: CategoryInfo[] = [
  { id: 'banks', label: 'Bankkonten', icon: 'account_balance', about: 'Girokonto, Tagesgeld, Bargeld', type: 'Bank', classes: ['Cash'] },
  { id: 'brokers', label: 'Broker', icon: 'show_chart', about: 'Aktien, ETFs, Anleihen, Fonds', type: 'Broker', classes: ['Securities'] },
  { id: 'exchanges', label: 'Kryptobörsen', icon: 'currency_bitcoin', about: 'Coins, Guthaben und Futures bei Börsen', type: 'Exchange', classes: [] },
  { id: 'wallets', label: 'Wallets', icon: 'account_balance_wallet', about: 'Coins, die du selbst verwahrst', type: 'Wallet', classes: ['Crypto'] },
  { id: 'property', label: 'Immobilien', icon: 'home', about: 'Häuser, Wohnungen, Grundstücke', classes: ['RealEstate'] },
  { id: 'other', label: 'Weitere Vermögenswerte', icon: 'grid_view', about: 'Edelmetalle, Sonstiges, Schulden', classes: ['Metals', 'Other', 'Debt'] },
];

export const CATEGORY_OF: Record<AccountType, CategoryId> = { Broker: 'brokers', Exchange: 'exchanges', Wallet: 'wallets', Bank: 'banks' };

export interface AccountCategory extends Omit<CategoryInfo, 'type' | 'classes'> {
  accounts: Account[];
  /** Selbst Eingetragenes ohne Konto. */
  entries: WealthPosition[];
  /** `null`: noch kein Wert bekannt. */
  valueEur: number | null;
  /** So viele Positionen haben keinen Kurs und fehlen im Wert. */
  unpriced: number;
  /** Steht auch an der zugeklappten Karte. */
  problems: string[];
}

/** Konten und selbst Eingetragenes nach Kategorien; leere fallen weg. */
export function categoriesOf(accounts: Account[], wealth: WealthView | null, connections: Connection[], ledger: AccountLedgerStatus[]): AccountCategory[] {
  const positions = wealth?.groups.flatMap((g) => g.positions) ?? [];
  return CATEGORIES.flatMap(({ type, classes, ...info }) => {
    const own = accounts.filter((a) => a.type === type);
    const entries = positions.filter((p) => p.possessionId && !p.accountId && classes.includes(p.class));
    if (own.length + entries.length === 0) return [];
    const all = [...positions.filter((p) => own.some((a) => a.id === p.accountId)), ...entries];
    const known = all.flatMap((p) => p.valueEur ?? []);
    const named = (text: string, wrong: (a: Account) => boolean) => {
      const names = own.filter(wrong).map((a) => a.name);
      return names.length ? [`${text}: ${names.join(', ')}`] : [];
    };
    return [{
      ...info, accounts: own, entries, valueEur: known.length ? known.reduce((sum, v) => sum + v, 0) : null, unpriced: all.length - known.length,
      problems: [
        ...named('Abruf gestört', (a) => connections.some((c) => c.accountId === a.id && !!c.error)),
        ...named('Buchungen fehlen', (a) => ledger.some((l) => l.accountId === a.id && l.state === 'Gap')),
        ...named('Datenbestand prüfen', (a) => ledger.some((l) => l.accountId === a.id && l.state === 'Warning')),
        ...named('Angaben fehlen', (a) => missingInfo(a).length > 0),
      ],
    }];
  });
}
