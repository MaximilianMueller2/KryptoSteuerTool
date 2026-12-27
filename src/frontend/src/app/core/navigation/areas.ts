export interface NavTab { path: string; label: string; id: string; exact?: boolean }

/** Hauptbereich der App mit seinen Seiten. `paths` sind die ersten Teile aller Adressen, die dazugehören. */
export interface NavArea { id: 'tax' | 'wealth' | 'market'; label: string; icon: string; purpose: string; paths: string[]; tabs: NavTab[] }

/** Die Steuer ist der Zweck der App und steht vorn. Die Konten gehören zum Vermögen: Aus ihnen entstehen Bestand und Verlauf, und ihre Buchungen sind die Grundlage der Steuer. */
export const NAV_AREAS: NavArea[] = [
  {
    id: 'tax', label: 'Steuer', icon: 'receipt_long', purpose: 'Vom Börsen-Export zur fertigen Steuererklärung', paths: ['', 'meldung', 'steuererklaerung'],
    tabs: [
      { path: '/', label: 'Übersicht', id: 'overview', exact: true },
      { path: '/meldung', label: 'Krypto prüfen', id: 'check' },
      { path: '/steuererklaerung', label: 'Steuererklärung', id: 'return' },
    ],
  },
  {
    id: 'wealth', label: 'Vermögen', icon: 'account_balance_wallet', purpose: 'Was du besitzt und wo es liegt, mit laufenden Kursen', paths: ['cockpit', 'konten'],
    tabs: [
      { path: '/cockpit', label: 'Cockpit', id: 'cockpit' },
      { path: '/konten', label: 'Konten', id: 'accounts' },
    ],
  },
  {
    id: 'market', label: 'Markt', icon: 'monitoring', purpose: 'Wo steht der Markt, wohin kann es gehen, und was steckt hinter den Coins? Zählt nicht für die Steuer.', paths: ['markt'],
    tabs: [
      { path: '/markt', label: 'Lage', id: 'now', exact: true },
      { path: '/markt/indikatoren', label: 'Indikatoren', id: 'indicators' },
      { path: '/markt/prognose', label: 'Prognose', id: 'forecast' },
      { path: '/markt/coins', label: 'Coins', id: 'coins' },
    ],
  },
];

/** Erster Teil einer Adresse, ohne Abfrage und Anker. */
const firstPart = (url: string): string => url.split(/[?#]/)[0].split('/')[1] ?? '';

/** Bereich, zu dem eine Adresse gehört; Technisches wie der Systemstatus gehört zu keinem. */
export const areaOf = (url: string): NavArea | null => NAV_AREAS.find((a) => a.paths.includes(firstPart(url))) ?? null;

export function isCurrent(tab: NavTab, url: string): boolean {
  const path = url.split(/[?#]/)[0] || '/';
  return tab.exact ? path === tab.path : path === tab.path || path.startsWith(`${tab.path}/`);
}
