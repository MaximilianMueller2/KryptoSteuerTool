import { AccountType } from '../../core/api/models';
import { ApiAccess, GENERIC, PROVIDERS, Provider } from './provider-list';

export { GENERIC, PROVIDERS } from './provider-list';
export type { ApiAccess, ExportGuide, Provider } from './provider-list';

/** Kontoarten im Klartext; `group` ist die Überschrift in der Suche, `explain` der Unterschied in einem Satz. */
export const ACCOUNT_TYPES: { value: AccountType; label: string; group: string; icon: string; explain: string }[] = [
  { value: 'Exchange', label: 'Kryptobörse', group: 'Kryptobörsen', icon: 'currency_bitcoin', explain: 'Hier kaufst und tauschst du Kryptowerte direkt und kannst sie auch auszahlen lassen.' },
  { value: 'Broker', label: 'Broker mit Depot', group: 'Broker und Depots', icon: 'show_chart', explain: 'Eine Bank oder App mit Depot, vor allem für Aktien und ETFs. Krypto gibt es dort nebenbei.' },
  { value: 'Wallet', label: 'Wallet', group: 'Wallets', icon: 'wallet', explain: 'Du verwahrst die Coins selbst, zum Beispiel auf einem Gerät oder in einer App.' },
  { value: 'Bank', label: 'Bankkonto', group: 'Bankkonten', icon: 'account_balance', explain: 'Girokonto oder Tagesgeld. Guthaben und Umsätze kommen von selbst, für die Steuer zählt es nicht.' },
];

export function typeLabel(type: AccountType): string {
  return ACCOUNT_TYPES.find((t) => t.value === type)?.label ?? type;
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

const normalize = (s: string) => s.toLowerCase().replace(/[^a-z0-9]/g, '');

const namesOf = (p: Provider) => [p.name, p.platform, ...(p.aliases ?? [])].map(normalize);

/** Bekannter Anbieter zur Plattform; auch der ausgeschriebene Name und andere Schreibweisen zählen („Scalable Capital“, „ByBit“). Viele Banken gibt es als Depot und als Bankkonto, dann entscheidet die Art. */
export function knownProvider(platform: string, type?: AccountType): Provider | undefined {
  const wanted = normalize(platform);
  const found = wanted ? PROVIDERS.filter((p) => namesOf(p).includes(wanted)) : [];
  return found.find((p) => p.type === type) ?? found.find((p) => p.type !== 'Bank') ?? found[0];
}

/** Ob sich zwei Wörter höchstens um einen Buchstaben unterscheiden (vertippt, vergessen, zu viel oder vertauscht). */
function almostEqual(a: string, b: string): boolean {
  if (Math.abs(a.length - b.length) > 1) return false;
  let start = 0;
  while (start < a.length && a[start] === b[start]) start++;
  let end = 0;
  while (end < Math.min(a.length, b.length) - start && a[a.length - 1 - end] === b[b.length - 1 - end]) end++;
  const restA = a.slice(start, a.length - end);
  const restB = b.slice(start, b.length - end);
  return (restA.length <= 1 && restB.length <= 1) || (restA.length === 2 && restA === [...restB].reverse().join(''));
}

/** Bekannte Anbieter zum Suchtext: Wortanfang zuerst, dann Treffer mittendrin, zuletzt Tippfehler. Ohne Text kommen alle. */
export function searchProviders(query: string): Provider[] {
  const wanted = normalize(query);
  if (!wanted) return PROVIDERS;
  const rank = (p: Provider): number => {
    const names = namesOf(p);
    if (names.some((n) => n.startsWith(wanted))) return 0;
    if (wanted.length >= 2 && names.some((n) => n.includes(wanted))) return 1;
    // Tippfehler auch beim halb getippten Namen verzeihen; kurze Wörter wären zu beliebig.
    if (wanted.length >= 4 && names.some((n) => almostEqual(n, wanted) || almostEqual(n.slice(0, wanted.length), wanted))) return 2;
    return 3;
  };
  return PROVIDERS.map((p) => ({ p, rank: rank(p) }))
    .filter((r) => r.rank < 3)
    .sort((a, b) => a.rank - b.rank)
    .map((r) => r.p);
}

/** Zugang für den automatischen Abruf, wenn die App die Börse anbinden kann. */
export function apiOf(platform: string): ApiAccess | undefined {
  return knownProvider(platform)?.api;
}

export function providerOf(platform: string, type: AccountType): Provider {
  const known = knownProvider(platform, type);
  // Ein Bankkonto wird anders verbunden als ein Depot; eine Verwechslung führte zur falschen Anleitung.
  return known && (known.type === 'Bank') === (type === 'Bank') ? known : GENERIC.find((p) => p.type === type)!;
}

/** Anzeigename der Plattform („TradeRepublic“ → „Trade Republic“); leer beim internen Namen für unbekannte Anbieter. */
export function platformLabel(platform: string, type?: AccountType): string {
  if (platform.toLowerCase() === 'generic') return '';
  const known = knownProvider(platform, type);
  return known && (type === undefined || (known.type === 'Bank') === (type === 'Bank')) ? known.label : platform;
}

/** Was fürs Finanzamt noch fehlt: Kennung immer, Land bei Börsen und Brokern; Bankkonten stehen nicht im Report. */
export function missingInfo(account: { type: AccountType; country?: string | null; identifier?: string | null }): string[] {
  if (account.type === 'Bank') return [];
  const missing: string[] = [];
  if (!account.identifier?.trim()) missing.push('Kennung');
  if (account.type !== 'Wallet' && !account.country?.trim()) missing.push('Land');
  return missing;
}
