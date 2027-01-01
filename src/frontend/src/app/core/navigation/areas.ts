import { Params } from '@angular/router';
import type { WorldId } from '../api/market-api';
import { OVERVIEW, VIEW_PARAM } from './current-view';

interface NavEntry { label: string; id: string; icon: string; /** Frage, die man dort beantwortet bekommt. Steht im Menü, auf der Startseite und in der Suche. */ about: string }

/** Seite eines Bereichs. `link` ist das Ziel, wenn es von `path` abweicht; `title` der volle Name, wenn `label` allein nicht sagt, worum es geht („Marktlage“ gibt es dreimal).
 * Teilen sich mehrere Seiten eine Adresse, nennt `view` ihre Angabe `?ansicht=`; sie heißt wie der erste Abschnitt, `parts` sind die übrigen, damit Verweise auf einen Abschnitt zur richtigen Seite führen (mit „-“ am Ende: alles, was so beginnt). */
export interface NavTab extends NavEntry { path: string; link?: string; title?: string; view?: string; parts?: string[] }

export type ClassId = 'crypto' | 'stocks' | 'commodities';

/** Anlageklasse im Bereich Markt mit ihren Seiten. Gleiche Seiten haben in jeder Klasse dieselbe `id`, damit ein Wechsel der Klasse auf der Seite bleibt. `worlds`: Märkte, aus denen sich ihre Lage ergibt. */
export interface NavClass { id: ClassId; label: string; icon: string; path: string; purpose: string; worlds: WorldId[]; tabs: NavTab[] }

/** Abschnitt einer Seite; `fragment` ist seine Sprungmarke. */
export interface NavSection extends NavEntry { fragment: string }

/** Hauptbereich der App mit seinen Seiten. `group`: Grundlage (die Konten, oben rechts), eigene Daten oder Markt. `paths` sind die ersten Teile aller Adressen, die dazugehören. `sections` sind Abschnitte einer einzelnen Seite; sie stehen nur in der Suche, weil ein Menü daraus immer auf dieselbe Seite führte. `classes` teilen den Markt in Krypto, Aktien und Rohstoffe. */
export interface NavArea {
  id: 'accounts' | 'tax' | 'wealth' | 'plan' | 'market'; group: 'base' | 'own' | 'market'; label: string; icon: string; purpose: string; paths: string[]; tabs: NavTab[]; sections?: NavSection[]; classes?: NavClass[];
}

/** Reihenfolge wie der Weg durch die App: Aus den Konten entsteht alles Weitere. Zuerst, was man hat, dann, was man daraus machen kann, dann die Steuer. Der Markt steht für sich und braucht keine eigenen Daten. */
export const NAV_AREAS: NavArea[] = [
  {
    id: 'accounts', group: 'base', label: 'Konten', icon: 'hub', purpose: 'Grundlage für alles Weitere: deine Banken, Börsen, Broker und Wallets', paths: ['konten'],
    tabs: [{ path: '/konten', label: 'Konten', id: 'accounts', icon: 'hub', about: 'Welche Banken, Börsen und Broker sind dabei, und wie kommt eins dazu?' }],
    sections: [
      { fragment: 'hochladen', label: 'Daten hochladen', id: 'upload', icon: 'upload_file', about: 'Wie kommen meine Käufe und Verkäufe hinein?' },
      { fragment: 'konten', label: 'Meine Konten', id: 'list', icon: 'account_balance', about: 'Was liegt gerade wo?' },
    ],
  },
  {
    id: 'wealth', group: 'own', label: 'Vermögen', icon: 'account_balance_wallet', purpose: 'Was du besitzt, mit laufenden Kursen', paths: ['cockpit'],
    tabs: [
      { path: '/cockpit', view: 'ueberblick', label: 'Gesamtwert', title: 'Vermögen', id: 'total', icon: 'account_balance_wallet', about: 'Wie viel ist alles zusammen wert, und wo liegt es?' },
      { path: '/cockpit', view: 'bestand', parts: ['bereich-', 'futures'], label: 'Bestand', id: 'holdings', icon: 'event_available', about: 'Was besitze ich genau, und wann ist es steuerfrei?' },
      { path: '/cockpit', view: 'verlauf', parts: ['geldfluss'], label: 'Verlauf', id: 'history', icon: 'show_chart', about: 'Wie hat es sich entwickelt, und was kam rein oder ging raus?' },
      { path: '/cockpit', view: 'depot', label: 'Streuung', id: 'depot', icon: 'layers', about: 'Welche Firmen und Länder stecken in meinen Fonds und Aktien?' },
    ],
    sections: [
      { fragment: 'orte', label: 'Wo liegt mein Geld?', id: 'places', icon: 'pin_drop', about: 'Welches Konto hält wie viel, und wie aktuell ist es?' },
      { fragment: 'anteile', label: 'Anteile', id: 'shares', icon: 'donut_small', about: 'Was macht wie viel davon aus?' },
      { fragment: 'futures', label: 'Offene Futures', id: 'futures', icon: 'speed', about: 'Wie viel steckt gerade in Futures, und wie steht es?' },
      { fragment: 'geldfluss', label: 'Geldfluss', id: 'cash-flow', icon: 'swap_vert', about: 'Was kommt rein, was geht raus?' },
    ],
  },
  {
    id: 'plan', group: 'own', label: 'Finanzplan', icon: 'account_balance_wallet', purpose: 'Wohin dein Geld geht und was du daraus machen kannst', paths: ['finanzplan'],
    tabs: [
      { path: '/finanzplan', view: 'ueberblick', label: 'Dein Stand', title: 'Finanzplan', id: 'now', icon: 'route', about: 'Wo stehe ich, und was ist der nächste Schritt?' },
      { path: '/finanzplan', view: 'ausgaben', parts: ['ungeklaert', 'regelmaessig'], label: 'Ausgaben', id: 'spending', icon: 'receipt', about: 'Wohin geht mein Geld, und was läuft regelmäßig?' },
      { path: '/finanzplan', view: 'sparrate', parts: ['sparen'], label: 'Sparen', id: 'saving', icon: 'payments', about: 'Wie viel kann ich sparen, und was bringt am meisten?' },
      { path: '/finanzplan', view: 'ziele', parts: ['leisten', 'reihenfolge'], label: 'Ziele und Pläne', id: 'planning', icon: 'flag', about: 'Was will ich erreichen, und kann ich es mir leisten?' },
      { path: '/finanzplan', view: 'bilanz', parts: ['absichern'], label: 'Schulden und Schutz', id: 'protection', icon: 'shield', about: 'Was gehört mir nach allen Schulden, und wie bin ich versichert?' },
      { path: '/finanzplan', view: 'monat', parts: ['kontrolle'], label: 'Rückblick', id: 'review', icon: 'calendar_month', about: 'Wie war der letzte Monat, und komme ich voran?' },
      { path: '/finanzplan', view: 'frage', label: 'KI fragen', id: 'ai', icon: 'chat', about: 'Was sagt eine KI zu meiner eigenen Frage?' },
    ],
  },
  {
    id: 'tax', group: 'own', label: 'Steuer', icon: 'receipt_long', purpose: 'In drei Schritten zur ausgefüllten Steuererklärung', paths: ['steuer', 'meldung', 'steuererklaerung'],
    tabs: [
      { path: '/steuer', label: 'Steuer-Übersicht', id: 'overview', icon: 'flag', about: 'Was muss ich als Nächstes tun?' },
      { path: '/meldung', link: '/meldung/neu', label: 'Krypto prüfen', id: 'check', icon: 'fact_check', about: 'Wie viel Gewinn muss ich versteuern?' },
      { path: '/steuer/wertpapiere', label: 'Aktien und Fonds', id: 'securities', icon: 'candlestick_chart', about: 'Was habe ich damit verdient, und ist die Steuer schon bezahlt?' },
      { path: '/steuererklaerung', label: 'Steuererklärung', id: 'return', icon: 'description', about: 'Wie viel bekomme ich zurück?' },
    ],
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

/** Bereiche im Hauptmenü. Die Konten sind die Grundlage für alle und stehen deshalb für sich oben rechts. */
export const MENU_AREAS: NavArea[] = NAV_AREAS.filter((a) => a.group !== 'base');

/** Ziel eines Menüpunkts. */
export interface NavTarget extends NavEntry { link: string; query: Params; current: boolean }

/** Seiten eines Bereichs oder einer Klasse, als Reiter und im Menü. */
export const tabTargets = (area: { tabs: NavTab[] }, url: string): NavTarget[] => area.tabs.map((t) => ({ ...t, link: linkOf(t), query: queryOf(t), current: t === currentTab(area, url) }));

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

/** Angabe hinter der Adresse. Die erste Ansicht ist die Vorgabe und braucht keine. */
export const queryOf = (tab: NavTab): Params => (tab.view && tab.view !== OVERVIEW ? { [VIEW_PARAM]: tab.view } : {});

/** Erster Teil einer Adresse, ohne Abfrage und Anker. */
const firstPart = (url: string): string => url.split(/[?#]/)[0].split('/')[1] ?? '';

/** Bereich, zu dem eine Adresse gehört; die Startseite und Technisches wie der Systemstatus gehören zu keinem. */
export const areaOf = (url: string): NavArea | null => NAV_AREAS.find((a) => a.paths.includes(firstPart(url))) ?? null;

/** Seite, zu der eine Ansicht oder ein Abschnitt gehört. */
const holding = (tabs: NavTab[], name: string | null): NavTab | undefined =>
  name ? tabs.find((t) => t.view === name || t.parts?.some((p) => p === name || (p.endsWith('-') && name.startsWith(p)))) : undefined;

/** Seite des Bereichs oder der Klasse, unter der eine Adresse liegt; passen mehrere, gilt die genaueste, bei gleicher Adresse die genannte Ansicht. */
export function currentTab(area: { tabs: NavTab[] }, url: string): NavTab | null {
  const path = pathOf(url);
  const [address, section] = url.split('#');
  const fitting = area.tabs.filter((t) => path === t.path || path.startsWith(`${t.path}/`)).sort((a, b) => b.path.length - a.path.length);
  return holding(fitting, new URLSearchParams(address.split('?')[1]).get(VIEW_PARAM)) ?? holding(fitting, section ?? null) ?? fitting[0] ?? null;
}

/** Die Seite, mit der es nach dieser weitergeht: durch die eigenen Bereiche in der Reihenfolge des Menüs. Nach der letzten geht es nicht weiter. */
export function nextTab(tab: NavTab): NavTab | null {
  const way = NAV_AREAS.filter((a) => a.group !== 'market').flatMap((a) => a.tabs);
  return way[way.indexOf(tab) + 1] ?? null;
}
