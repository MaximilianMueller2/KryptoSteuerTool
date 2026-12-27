interface NavEntry { label: string; id: string; icon: string; /** Frage, die man dort beantwortet bekommt. Steht im Menü, auf der Startseite und in der Suche. */ about: string }

/** Seite eines Bereichs. `link` ist das Ziel, wenn es von `path` abweicht. */
export interface NavTab extends NavEntry { path: string; link?: string }

/** Abschnitt einer Seite; `fragment` ist seine Sprungmarke. */
export interface NavSection extends NavEntry { fragment: string }

/** Hauptbereich der App mit seinen Seiten. `group`: eigene Daten oder Markt. `paths` sind die ersten Teile aller Adressen, die dazugehören. Bereiche mit nur einer Seite nennen im Menü deren Abschnitte. */
export interface NavArea {
  id: 'accounts' | 'tax' | 'wealth' | 'market' | 'coins'; group: 'own' | 'market'; label: string; icon: string; purpose: string; paths: string[]; tabs: NavTab[]; sections?: NavSection[];
}

/** Reihenfolge wie der Weg durch die App: Aus den Konten entstehen Steuer und Vermögen; der Markt steht für sich und braucht keine eigenen Daten. */
export const NAV_AREAS: NavArea[] = [
  {
    id: 'accounts', group: 'own', label: 'Konten', icon: 'hub', purpose: 'Grundlage für Steuer und Vermögen: deine Börsen, Broker und Wallets', paths: ['konten'],
    tabs: [{ path: '/konten', label: 'Konten', id: 'accounts', icon: 'hub', about: 'Was habe ich bei welcher Börse?' }],
    sections: [
      { fragment: 'hochladen', label: 'Daten hochladen', id: 'upload', icon: 'upload_file', about: 'Wie kommen meine Käufe und Verkäufe hinein?' },
      { fragment: 'konten', label: 'Meine Konten', id: 'list', icon: 'bolt', about: 'Was liegt gerade wo?' },
      { fragment: 'bestand', label: 'Bestand heute', id: 'holdings', icon: 'event_available', about: 'Wann kann ich was steuerfrei verkaufen?' },
    ],
  },
  {
    id: 'tax', group: 'own', label: 'Steuer', icon: 'receipt_long', purpose: 'Vom Börsen-Export zur fertigen Steuererklärung', paths: ['steuer', 'meldung', 'steuererklaerung'],
    tabs: [
      { path: '/steuer', label: 'Steuer-Übersicht', id: 'overview', icon: 'flag', about: 'Was muss ich als Nächstes tun?' },
      { path: '/meldung', link: '/meldung/neu', label: 'Krypto prüfen', id: 'check', icon: 'fact_check', about: 'Wie viel Gewinn muss ich versteuern?' },
      { path: '/steuererklaerung', label: 'Steuererklärung', id: 'return', icon: 'description', about: 'Wie viel bekomme ich zurück?' },
    ],
  },
  {
    id: 'wealth', group: 'own', label: 'Vermögen', icon: 'account_balance_wallet', purpose: 'Was du besitzt, mit laufenden Kursen', paths: ['cockpit'],
    tabs: [{ path: '/cockpit', label: 'Vermögen', id: 'cockpit', icon: 'account_balance_wallet', about: 'Wie viel ist alles zusammen wert?' }],
    sections: [
      { fragment: 'gesamt', label: 'Gesamtwert', id: 'total', icon: 'payments', about: 'Wie viel ist alles zusammen wert?' },
      { fragment: 'anteile', label: 'Anteile', id: 'shares', icon: 'donut_small', about: 'Was macht wie viel davon aus?' },
      { fragment: 'verlauf', label: 'Verlauf', id: 'history', icon: 'show_chart', about: 'Wie hat es sich entwickelt?' },
    ],
  },
  {
    id: 'market', group: 'market', label: 'Markt', icon: 'monitoring', purpose: 'Zum Nachschauen. Zählt nicht für die Steuer.', paths: ['markt'],
    tabs: [
      { path: '/markt', label: 'Marktlage', id: 'now', icon: 'speed', about: 'Steigen oder fallen die Märkte gerade?' },
      { path: '/markt/indikatoren', label: 'Bitcoin-Indikatoren', id: 'indicators', icon: 'query_stats', about: 'Ist Bitcoin gerade teuer oder günstig?' },
      { path: '/markt/prognose', label: 'Kursprognose', id: 'forecast', icon: 'timeline', about: 'Wohin könnte der Kurs laufen?' },
    ],
  },
  {
    id: 'coins', group: 'market', label: 'Coin-Check', icon: 'manage_search', purpose: 'Was hinter den Coins steckt. Keine Anlageempfehlung.', paths: ['coins'],
    tabs: [{ path: '/coins', label: 'Coin-Check', id: 'coins', icon: 'manage_search', about: 'Was steckt hinter einem Coin?' }],
    sections: [
      { fragment: 'wunsch', label: 'Passenden Coin finden', id: 'wish', icon: 'tune', about: 'Welcher Coin ist stark, wo es mir wichtig ist?' },
      { fragment: 'liste', label: 'Coins vergleichen', id: 'list', icon: 'format_list_numbered', about: 'Wie schneiden die Coins gegeneinander ab?' },
    ],
  },
];

/** Ziel eines Menüpunkts. */
export interface NavTarget extends NavEntry { link: string; fragment?: string; current: boolean }

export const tabTargets = (area: NavArea, url: string): NavTarget[] => area.tabs.map((t) => ({ ...t, link: linkOf(t), current: t === currentTab(area, url) }));

/** Menüpunkte eines Bereichs: seine Seiten oder, wenn es nur eine gibt, deren Abschnitte. */
export const targetsOf = (area: NavArea, url: string): NavTarget[] => area.sections?.map((s) => ({ ...s, link: linkOf(area.tabs[0]), current: false })) ?? tabTargets(area, url);

export const linkOf = (tab: NavTab): string => tab.link ?? tab.path;

/** Erster Teil einer Adresse, ohne Abfrage und Anker. */
const firstPart = (url: string): string => url.split(/[?#]/)[0].split('/')[1] ?? '';

/** Bereich, zu dem eine Adresse gehört; die Startseite und Technisches wie der Systemstatus gehören zu keinem. */
export const areaOf = (url: string): NavArea | null => NAV_AREAS.find((a) => a.paths.includes(firstPart(url))) ?? null;

/** Seite des Bereichs, unter der eine Adresse liegt; passen mehrere, gilt die genaueste. */
export function currentTab(area: NavArea, url: string): NavTab | null {
  const path = url.split(/[?#]/)[0];
  return area.tabs.filter((t) => path === t.path || path.startsWith(`${t.path}/`)).sort((a, b) => b.path.length - a.path.length)[0] ?? null;
}
