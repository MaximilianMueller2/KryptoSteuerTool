import { AccountType } from '../api/models';

/** Kontoarten im Klartext. */
export const ACCOUNT_TYPES: { value: AccountType; label: string; icon: string }[] = [
  { value: 'Exchange', label: 'Börse', icon: 'currency_bitcoin' },
  { value: 'Broker', label: 'Broker / Depot', icon: 'account_balance' },
  { value: 'Wallet', label: 'Wallet', icon: 'wallet' },
];

export function typeLabel(type: AccountType): string {
  return ACCOUNT_TYPES.find((t) => t.value === type)?.label ?? type;
}

export function typeIcon(type: AccountType): string {
  return ACCOUNT_TYPES.find((t) => t.value === type)?.icon ?? 'account_balance_wallet';
}

/** Häufige Sitzländer von Börsen und Brokern (ISO-3166-Code). */
export const COUNTRIES: { code: string; name: string }[] = [
  { code: 'DE', name: 'Deutschland' },
  { code: 'AT', name: 'Österreich' },
  { code: 'CH', name: 'Schweiz' },
  { code: 'NL', name: 'Niederlande' },
  { code: 'LU', name: 'Luxemburg' },
  { code: 'IE', name: 'Irland' },
  { code: 'FR', name: 'Frankreich' },
  { code: 'MT', name: 'Malta' },
  { code: 'CY', name: 'Zypern' },
  { code: 'LT', name: 'Litauen' },
  { code: 'EE', name: 'Estland' },
  { code: 'GB', name: 'Vereinigtes Königreich' },
  { code: 'US', name: 'USA' },
  { code: 'SC', name: 'Seychellen' },
  { code: 'KY', name: 'Kaimaninseln' },
  { code: 'VG', name: 'Britische Jungferninseln' },
  { code: 'SG', name: 'Singapur' },
  { code: 'AE', name: 'Vereinigte Arabische Emirate' },
];

export function countryName(code: string | null | undefined): string | null {
  if (!code) return null;
  return COUNTRIES.find((c) => c.code === code.toUpperCase())?.name ?? code.toUpperCase();
}

/** Vorlage für bekannte Anbieter: füllt Art, Plattform und Land und erklärt, wo die Kennung steht. */
export interface Provider {
  label: string;
  name: string;
  type: AccountType;
  platform: string;
  country: string | null;
  identifierLabel: string;
  identifierHint: string;
}

export const PROVIDERS: Provider[] = [
  {
    label: 'Trade Republic', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE',
    identifierLabel: 'Depot- oder Kundennummer',
    identifierHint: 'Steht auf der Jahressteuerbescheinigung und den Abrechnungen (PDF) von Trade Republic.',
  },
  {
    label: 'Bitget', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC',
    identifierLabel: 'UID',
    identifierHint: 'Wird automatisch übernommen, sobald ein API-Key hinterlegt ist. Sonst steht sie in deinem Bitget-Profil.',
  },
  {
    label: 'Bitvavo', name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL',
    identifierLabel: 'Kunden-ID',
    identifierHint: 'Steht in deinem Bitvavo-Konto unter den Einstellungen oder auf Dokumenten von Bitvavo.',
  },
];

/** Vorlagen für Konten ohne festen Anbieter. */
export const GENERIC: Provider[] = [
  {
    label: 'Wallet', name: '', type: 'Wallet', platform: 'Wallet', country: null,
    identifierLabel: 'Öffentliche Wallet-Adresse',
    identifierHint: 'Nur die öffentliche Adresse eintragen, niemals Seed-Phrase oder privaten Schlüssel.',
  },
  {
    label: 'Andere Börse', name: '', type: 'Exchange', platform: '', country: null,
    identifierLabel: 'Kunden-ID / UID',
    identifierHint: 'Die Kunden-ID steht meist im Profil oder in den Kontoeinstellungen der Börse.',
  },
];

export function providerOf(platform: string, type: AccountType): Provider {
  const known = PROVIDERS.find((p) => p.platform.toLowerCase() === platform.toLowerCase());
  if (known) return known;
  return type === 'Wallet' ? GENERIC[0] : { ...GENERIC[1], type };
}

/** Anzeigename der Plattform („TradeRepublic“ → „Trade Republic“); leer beim internen Namen für unbekannte Anbieter. */
export function platformLabel(platform: string): string {
  if (platform.toLowerCase() === 'generic') return '';
  return PROVIDERS.find((p) => p.platform.toLowerCase() === platform.toLowerCase())?.label ?? platform;
}

/** Was fürs Finanzamt noch fehlt: Kennung immer, Land bei Börsen und Brokern. */
export function missingInfo(account: { type: AccountType; country?: string | null; identifier?: string | null }): string[] {
  const missing: string[] = [];
  if (!account.identifier?.trim()) missing.push('Kennung');
  if (account.type !== 'Wallet' && !account.country?.trim()) missing.push('Land');
  return missing;
}
