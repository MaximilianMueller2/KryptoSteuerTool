import type { WorldId } from '../api/market-api';

interface NavEntry { label: string; id: string; icon: string; /** Frage, die man dort beantwortet bekommt. Steht im Menü, auf der Startseite und in der Suche. */ about: string }

/** Seite eines Bereichs. `link` ist das Ziel, wenn es von `path` abweicht; `title` der volle Name, wenn `label` allein nicht sagt, worum es geht („Marktlage“ gibt es dreimal). */
export interface NavTab extends NavEntry { path: string; link?: string; title?: string }

export type ClassId = 'crypto' | 'stocks' | 'commodities';

/** Anlageklasse im Bereich Markt mit ihren Seiten. Gleiche Seiten haben in jeder Klasse dieselbe `id`, damit ein Wechsel der Klasse auf der Seite bleibt. `worlds`: Märkte, aus denen sich ihre Lage ergibt. */
export interface NavClass { id: ClassId; label: string; icon: string; path: string; purpose: string; worlds: WorldId[]; tabs: NavTab[] }

/** Abschnitt einer Seite; `fragment` ist seine Sprungmarke. */
export interface NavSection extends NavEntry { fragment: string }

/** Hauptbereich der App mit seinen Seiten. `group`: eigene Daten oder Markt. `paths` sind die ersten Teile aller Adressen, die dazugehören. `sections` sind Abschnitte einer einzelnen Seite; sie stehen nur in der Suche, weil ein Menü daraus immer auf dieselbe Seite führte. `classes` teilen den Markt in Krypto, Aktien und Rohstoffe. */
export interface NavArea {
  id: 'accounts' | 'tax' | 'wealth' | 'plan' | 'market'; group: 'own' | 'market'; label: string; icon: string; purpose: string; paths: string[]; tabs: NavTab[]; sections?: NavSection[]; classes?: NavClass[];
}

/** Reihenfolge wie der Weg durch die App: Aus den Konten entstehen Steuer, Vermögen und Finanzplan; der Markt steht für sich und braucht keine eigenen Daten. */
export const NAV_AREAS: NavArea[] = [
  {
    id: 'accounts', group: 'own', label: 'Konten', icon: 'hub', purpose: 'Grundlage für alles Weitere: deine Banken, Börsen, Broker und Wallets', paths: ['konten'],
    tabs: [{ path: '/konten', label: 'Konten', id: 'accounts', icon: 'hub', about: 'Was habe ich bei welcher Börse?' }],
    sections: [
      { fragment: 'hochladen', label: 'Daten hochladen', id: 'upload', icon: 'upload_file', about: 'Wie kommen meine Käufe und Verkäufe hinein?' },
      { fragment: 'konten', label: 'Meine Konten', id: 'list', icon: 'bolt', about: 'Was liegt gerade wo?' },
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
      { fragment: 'orte', label: 'Wo liegt mein Geld?', id: 'places', icon: 'pin_drop', about: 'Welches Konto hält wie viel, und wie aktuell ist es?' },
      { fragment: 'anteile', label: 'Anteile', id: 'shares', icon: 'donut_small', about: 'Was macht wie viel davon aus?' },
      { fragment: 'bestand', label: 'Bestand heute', id: 'holdings', icon: 'event_available', about: 'Wann kann ich was steuerfrei verkaufen?' },
      { fragment: 'depot', label: 'Was steckt in deinem Depot?', id: 'depot', icon: 'layers', about: 'Welche Firmen und Länder besitze ich wirklich?' },
      { fragment: 'verlauf', label: 'Verlauf', id: 'history', icon: 'show_chart', about: 'Wie hat es sich entwickelt?' },
      { fragment: 'geldfluss', label: 'Geldfluss', id: 'cash-flow', icon: 'swap_vert', about: 'Was kommt rein, was geht raus?' },
    ],
  },
  {
    id: 'plan', group: 'own', label: 'Finanzplan', icon: 'savings', purpose: 'Wohin dein Geld geht und was du damit machen kannst', paths: ['finanzplan'],
    tabs: [{ path: '/finanzplan', label: 'Finanzplan', id: 'plan', icon: 'savings', about: 'Wohin geht mein Geld?' }],
  },
  {
    id: 'market', group: 'market', label: 'Markt', icon: 'monitoring', purpose: 'Zum Nachschauen. Zählt nicht für die Steuer.', paths: ['markt'],
    tabs: [{ path: '/markt', label: 'Alle Märkte', id: 'overview', icon: 'dashboard', about: 'Wie stehen Krypto, Aktien und Rohstoffe gerade?' }, { path: '/markt/wissen', label: 'Geldanlage verstehen', id: 'knowledge', icon: 'school', about: 'Was brachten Geldanlagen früher, und wie tief fielen sie?' }],
    // Eine Seite steht hier erst, wenn sie etwas zeigt; der Plan für die übrigen steht in docs/17-markt-konzept.md.
    classes: [
      {
        id: 'crypto', label: 'Krypto', icon: 'currency_bitcoin', path: '/markt/krypto', purpose: 'Bitcoin und andere Coins. Zählt nicht für die Steuer.', worlds: ['bitcoin', 'og', 'alts'],
        tabs: [
          { path: '/markt/krypto/lage', label: 'Marktlage', title: 'Marktlage Krypto', id: 'now', icon: 'speed', about: 'Steigen oder fallen die Coins, und warum?' },
          { path: '/markt/krypto/indikatoren', label: 'Indikatoren', title: 'Indikatoren Krypto', id: 'indicators', icon: 'query_stats', about: 'Ist ein Coin gerade teuer oder günstig?' },
          { path: '/markt/krypto/prognose', label: 'Kursprognose', title: 'Kursprognose Krypto', id: 'forecast', icon: 'timeline', about: 'Wohin könnte der Kurs laufen?' },
          { path: '/markt/krypto/coins', label: 'Coin-Check', id: 'coins', icon: 'manage_search', about: 'Was steckt hinter einem Coin?' },
        ],
      },
      {
        id: 'stocks', label: 'Aktien', icon: 'apartment', path: '/markt/aktien', purpose: '42 Aktienmärkte weltweit. Zählt nicht für die Steuer.', worlds: ['stocks'],
        tabs: [
          { path: '/markt/aktien/lage', label: 'Marktlage', title: 'Marktlage Aktien', id: 'now', icon: 'speed', about: 'Welche Länder laufen gut, welche schlecht?' },
          { path: '/markt/aktien/indikatoren', label: 'Indikatoren', title: 'Indikatoren Aktien', id: 'indicators', icon: 'query_stats', about: 'Welche Signale schlagen an, und halfen sie früher?' },
          { path: '/markt/aktien/prognose', label: 'Kursprognose', title: 'Kursprognose Aktien', id: 'forecast', icon: 'timeline', about: 'Wo könnten die Märkte in einem Jahr stehen?' },
          { path: '/markt/aktien/check', label: 'Aktien-Check', id: 'check', icon: 'manage_search', about: 'Was steckt hinter einer Aktie?' },
        ],
      },
      {
        id: 'commodities', label: 'Rohstoffe', icon: 'diamond', path: '/markt/rohstoffe', purpose: '14 Rohstoffe von Gold bis Kakao. Zählt nicht für die Steuer.', worlds: ['commodities'],
        tabs: [
          { path: '/markt/rohstoffe/lage', label: 'Marktlage', title: 'Marktlage Rohstoffe', id: 'now', icon: 'speed', about: 'Was wird teurer, was billiger?' },
          { path: '/markt/rohstoffe/indikatoren', label: 'Indikatoren', title: 'Indikatoren Rohstoffe', id: 'indicators', icon: 'query_stats', about: 'Welche Signale schlagen an, und halfen sie früher?' },
          { path: '/markt/rohstoffe/prognose', label: 'Kursprognose', title: 'Kursprognose Rohstoffe', id: 'forecast', icon: 'timeline', about: 'Wo könnten die Preise in einem Jahr stehen?' },
        ],
      },
    ],
  },
];

/** Ziel eines Menüpunkts. */
export interface NavTarget extends NavEntry { link: string; current: boolean }

/** Seiten eines Bereichs oder einer Klasse, als Reiter und im Menü. */
export const tabTargets = (area: { tabs: NavTab[] }, url: string): NavTarget[] => area.tabs.map((t) => ({ ...t, link: linkOf(t), current: t === currentTab(area, url) }));

/** Klasse, zu der eine Adresse gehört; die Übersicht über alle Märkte gehört zu keiner. */
export const classOf = (area: NavArea, url: string): NavClass | null => {
  const path = pathOf(url);
  return area.classes?.find((c) => path === c.path || path.startsWith(`${c.path}/`)) ?? null;
};

/** Schalter zwischen den Klassen: Er führt zur gleichen Seite der anderen Klasse, sonst zu deren erster. */
export function classTargets(area: NavArea, url: string): { id: ClassId; label: string; icon: string; link: string; current: boolean }[] {
  const here = classOf(area, url);
  const page = here && currentTab(here, url)?.id;
  return (area.classes ?? []).map((c) => ({ id: c.id, label: c.label, icon: c.icon, link: linkOf(c.tabs.find((t) => t.id === page) ?? c.tabs[0]), current: c === here }));
}

/** Name einer Seite außerhalb ihres Menüs. */
export const titleOf = (tab: NavTab): string => tab.title ?? tab.label;

/** Alle Seiten eines Bereichs, auch die seiner Klassen. */
export const pagesOf = (area: NavArea): NavTab[] => [...area.tabs, ...(area.classes ?? []).flatMap((c) => c.tabs)];

const pathOf = (url: string): string => url.split(/[?#]/)[0];

export const linkOf = (tab: NavTab): string => tab.link ?? tab.path;

/** Erster Teil einer Adresse, ohne Abfrage und Anker. */
const firstPart = (url: string): string => url.split(/[?#]/)[0].split('/')[1] ?? '';

/** Bereich, zu dem eine Adresse gehört; die Startseite und Technisches wie der Systemstatus gehören zu keinem. */
export const areaOf = (url: string): NavArea | null => NAV_AREAS.find((a) => a.paths.includes(firstPart(url))) ?? null;

/** Seite des Bereichs oder der Klasse, unter der eine Adresse liegt; passen mehrere, gilt die genaueste. */
export function currentTab(area: { tabs: NavTab[] }, url: string): NavTab | null {
  const path = pathOf(url);
  return area.tabs.filter((t) => path === t.path || path.startsWith(`${t.path}/`)).sort((a, b) => b.path.length - a.path.length)[0] ?? null;
}
