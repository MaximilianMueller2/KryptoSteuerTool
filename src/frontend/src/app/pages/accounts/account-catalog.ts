import { AccountType, ApiProviderKey } from '../../core/api/models';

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
  /** Zugang für den automatischen Abruf; fehlt er, erklärt `manualHint`, wie die Daten aktuell bleiben. */
  api?: ApiAccess;
  manualHint?: string;
}

export interface ApiAccess {
  key: ApiProviderKey;
  /** Ob zum Key eine Passphrase gehört. */
  passphrase: boolean;
  steps: string[];
}

export const PROVIDERS: Provider[] = [
  {
    label: 'Trade Republic', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE',
    identifierLabel: 'Depot- oder Kundennummer',
    identifierHint: 'Steht auf der Jahressteuerbescheinigung und den Abrechnungen (PDF) von Trade Republic.',
    manualHint: 'Trade Republic erlaubt keinen automatischen Abruf. Lade ab und zu einen neuen Export hoch, spätestens vor der Steuererklärung.',
  },
  {
    label: 'Scalable Capital', name: 'Scalable Capital', type: 'Broker', platform: 'Scalable', country: 'DE',
    identifierLabel: 'Depotnummer',
    identifierHint: 'Die Depotnummer genügt; eine Kunden-ID brauchst du nicht. Sie steht auf Abrechnungen und Steuerbescheinigung.',
    manualHint: 'Scalable wird noch nicht automatisch abgerufen. Lade ab und zu einen neuen Export hoch, spätestens vor der Steuererklärung.',
  },
  {
    label: 'Bitget', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC',
    identifierLabel: 'UID',
    identifierHint: 'Wird automatisch übernommen, sobald ein API-Key hinterlegt ist. Sonst steht sie in deinem Bitget-Profil.',
    api: {
      key: 'bitget', passphrase: true,
      steps: [
        'In Bitget unter API-Verwaltung einen neuen API-Key anlegen und nur Leserechte anhaken.',
        'Die Passphrase legst du dabei selbst fest; notiere sie.',
        'Key, Secret und Passphrase hier eintragen. Sie werden verschlüsselt gespeichert und nie wieder angezeigt; die UID wird als Kennung übernommen.',
      ],
    },
  },
  {
    label: 'Bitvavo', name: 'Bitvavo', type: 'Exchange', platform: 'Bitvavo', country: 'NL',
    identifierLabel: 'Kunden-ID',
    identifierHint: 'Steht in deinem Bitvavo-Konto unter den Einstellungen oder auf Dokumenten von Bitvavo.',
    api: {
      key: 'bitvavo', passphrase: false,
      steps: [
        'In Bitvavo in den Einstellungen unter API einen neuen API-Key anlegen und nur das Leserecht anhaken, nicht Handeln oder Auszahlen.',
        'Key und Secret gleich kopieren; das Secret wird später nicht mehr angezeigt.',
        'Beides hier eintragen. Es wird verschlüsselt gespeichert und nie wieder angezeigt.',
      ],
    },
  },
];

/** Vorlagen für Konten ohne festen Anbieter. */
export const GENERIC: Provider[] = [
  {
    label: 'Andere Börse', name: '', type: 'Exchange', platform: '', country: null,
    identifierLabel: 'Kunden-ID / UID',
    identifierHint: 'Die Kunden-ID steht meist im Profil oder in den Kontoeinstellungen der Börse.',
  },
  {
    label: 'Anderer Broker', name: '', type: 'Broker', platform: '', country: null,
    identifierLabel: 'Depotnummer',
    identifierHint: 'Depot- oder Kundennummer; sie steht auf Abrechnungen und Steuerbescheinigung.',
  },
  {
    label: 'Wallet', name: '', type: 'Wallet', platform: 'Wallet', country: null,
    identifierLabel: 'Öffentliche Wallet-Adresse',
    identifierHint: 'Nur die öffentliche Adresse eintragen, niemals Seed-Phrase oder privaten Schlüssel.',
  },
];

const normalize = (s: string) => s.toLowerCase().replace(/[^a-z0-9]/g, '');

/** Bekannter Anbieter zur Plattform; auch der ausgeschriebene Name zählt („Scalable Capital“). */
function knownProvider(platform: string): Provider | undefined {
  const wanted = normalize(platform);
  return PROVIDERS.find((p) => normalize(p.platform) === wanted || normalize(p.name) === wanted);
}

/** Zugang für den automatischen Abruf, wenn die App die Börse anbinden kann. */
export function apiOf(platform: string): ApiAccess | undefined {
  return knownProvider(platform)?.api;
}

export function providerOf(platform: string, type: AccountType): Provider {
  return knownProvider(platform) ?? GENERIC.find((p) => p.type === type)!;
}

/** Anzeigename der Plattform („TradeRepublic“ → „Trade Republic“); leer beim internen Namen für unbekannte Anbieter. */
export function platformLabel(platform: string): string {
  if (platform.toLowerCase() === 'generic') return '';
  return knownProvider(platform)?.label ?? platform;
}

/** Was fürs Finanzamt noch fehlt: Kennung immer, Land bei Börsen und Brokern. */
export function missingInfo(account: { type: AccountType; country?: string | null; identifier?: string | null }): string[] {
  const missing: string[] = [];
  if (!account.identifier?.trim()) missing.push('Kennung');
  if (account.type !== 'Wallet' && !account.country?.trim()) missing.push('Land');
  return missing;
}
