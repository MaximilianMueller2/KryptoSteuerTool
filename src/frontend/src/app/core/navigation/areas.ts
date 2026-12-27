interface NavEntry { label: string; id: string; icon: string; /** Was man dort findet, für das Menü. */ about: string }

/** Seite eines Bereichs. `link` ist das Ziel, wenn es von `path` abweicht. */
export interface NavTab extends NavEntry { path: string; link?: string; exact?: boolean }

/** Abschnitt einer Seite; `fragment` ist seine Sprungmarke. */
export interface NavSection extends NavEntry { fragment: string }

/** Hauptbereich der App mit seinen Seiten. `paths` sind die ersten Teile aller Adressen, die dazugehören. Bereiche mit nur einer Seite nennen im Menü deren Abschnitte. */
export interface NavArea {
  id: 'tax' | 'accounts' | 'wealth' | 'market'; label: string; icon: string; purpose: string; paths: string[]; tabs: NavTab[]; sections?: NavSection[];
}

/** Die Steuer ist der Zweck der App und steht vorn. Die Konten sind ein eigener Bereich, weil ihre Buchungen Steuer und Vermögen gleichermaßen tragen. */
export const NAV_AREAS: NavArea[] = [
  {
    id: 'tax', label: 'Steuer', icon: 'receipt_long', purpose: 'Vom Börsen-Export zur fertigen Steuererklärung', paths: ['', 'meldung', 'steuererklaerung'],
    tabs: [
      { path: '/', label: 'Übersicht', id: 'overview', exact: true, icon: 'flag', about: 'Dein nächster Schritt im Steuerjahr' },
      { path: '/meldung', link: '/meldung/neu', label: 'Krypto prüfen', id: 'check', icon: 'fact_check', about: 'Berechnen, Offenes klären, Report speichern' },
      { path: '/steuererklaerung', label: 'Steuererklärung', id: 'return', icon: 'description', about: 'Erstattung schätzen und ELSTER ausfüllen' },
    ],
  },
  {
    id: 'accounts', label: 'Konten', icon: 'hub', purpose: 'Grundlage für Steuer und Vermögen: deine Börsen, Broker und Wallets', paths: ['konten'],
    tabs: [{ path: '/konten', label: 'Konten', id: 'accounts', icon: 'hub', about: 'Alle Konten' }],
    sections: [
      { fragment: 'hochladen', label: 'Daten hochladen', id: 'upload', icon: 'upload_file', about: 'Exporte deiner Börsen und Broker' },
      { fragment: 'konten', label: 'Meine Konten', id: 'list', icon: 'bolt', about: 'Kontostände ansehen und live verbinden' },
      { fragment: 'bestand', label: 'Bestand heute', id: 'holdings', icon: 'event_available', about: 'Wann welcher Coin steuerfrei wird' },
    ],
  },
  {
    id: 'wealth', label: 'Vermögen', icon: 'account_balance_wallet', purpose: 'Was du besitzt, mit laufenden Kursen', paths: ['cockpit'],
    tabs: [{ path: '/cockpit', label: 'Cockpit', id: 'cockpit', icon: 'account_balance_wallet', about: 'Alles, was dir gehört' }],
    sections: [
      { fragment: 'gesamt', label: 'Gesamtwert', id: 'total', icon: 'payments', about: 'Alles, was dir gehört, in einer Zahl' },
      { fragment: 'anteile', label: 'Anteile', id: 'shares', icon: 'donut_small', about: 'Wie viel Prozent jede Position ausmacht' },
      { fragment: 'verlauf', label: 'Verlauf', id: 'history', icon: 'show_chart', about: 'Wert und Gewinn seit der ersten Buchung' },
    ],
  },
  {
    id: 'market', label: 'Markt', icon: 'monitoring', purpose: 'Wo steht der Markt, wohin kann es gehen, und was steckt hinter den Coins? Zählt nicht für die Steuer.', paths: ['markt'],
    tabs: [
      { path: '/markt', label: 'Lage', id: 'now', exact: true, icon: 'speed', about: 'Stimmung, Geldpolitik und Nachrichten' },
      { path: '/markt/indikatoren', label: 'Indikatoren', id: 'indicators', icon: 'query_stats', about: 'Wo Bitcoin im Zyklus steht' },
      { path: '/markt/prognose', label: 'Prognose', id: 'forecast', icon: 'timeline', about: 'Szenarien, Kursspannen und Kaufzonen' },
      { path: '/markt/coins', label: 'Coins', id: 'coins', icon: 'manage_search', about: 'Was hinter jedem Coin steckt' },
    ],
  },
];

/** Ziel eines Menüpunkts. */
export interface NavTarget extends NavEntry { link: string; fragment?: string; current: boolean }

/** Menüpunkte eines Bereichs: seine Seiten oder, wenn es nur eine gibt, deren Abschnitte. */
export function targetsOf(area: NavArea, url: string): NavTarget[] {
  if (area.sections) return area.sections.map((s) => ({ ...s, link: linkOf(area.tabs[0]), current: false }));
  return area.tabs.map((t) => ({ ...t, link: linkOf(t), current: isCurrent(t, url) }));
}

export const linkOf = (tab: NavTab): string => tab.link ?? tab.path;

/** Erster Teil einer Adresse, ohne Abfrage und Anker. */
const firstPart = (url: string): string => url.split(/[?#]/)[0].split('/')[1] ?? '';

/** Bereich, zu dem eine Adresse gehört; Technisches wie der Systemstatus gehört zu keinem. */
export const areaOf = (url: string): NavArea | null => NAV_AREAS.find((a) => a.paths.includes(firstPart(url))) ?? null;

export function isCurrent(tab: NavTab, url: string): boolean {
  const path = url.split(/[?#]/)[0] || '/';
  return tab.exact ? path === tab.path : path === tab.path || path.startsWith(`${tab.path}/`);
}
