import { Params } from '@angular/router';
import { NAV_AREAS, linkOf } from '../navigation/areas';

/** Ein Ziel der Suche. `words`: Begriffe, unter denen jemand danach sucht, ohne den Namen der Seite zu kennen. */
export interface SearchEntry { title: string; about: string; icon: string; link: string; query?: Params; fragment?: string; words?: string }

const view = (title: string, about: string, icon: string, link: string, ansicht: string, words = ''): SearchEntry => ({ title, about, icon, link, query: { ansicht }, words });
const [INDICATORS, FORECAST] = ['/markt/indikatoren', '/markt/prognose'];

/** Suchwörter zu den Seiten des Menüs, nach der Kennung ihres Eintrags. */
const WORDS: Record<string, string> = {
  accounts: 'Börse Broker Wallet Bitget Bitvavo Bybit Trade Republic Scalable API Key verbinden Anmeldung Guthaben Kontostand', 'accounts-upload': 'CSV Export Datei ZIP Import Transaktionen Buchungen Ordner Depot Handy OneDrive', 'accounts-holdings': 'Haltefrist steuerfrei ein Jahr FIFO',
  'tax-overview': 'Schritte Steuerjahr Report Finanzamt', 'tax-check': 'Gewinn Verlust FIFO Kurse fehlen Krypto-Report PDF Verlustvortrag Staking', 'tax-return': 'ELSTER Erstattung Lohn Gehaltsabrechnung Lohnsteuerbescheinigung Werbungskosten Profil Steuer-ID',
  wealth: 'Cockpit Portfolio Depot Besitz', 'wealth-shares': 'Kreisdiagramm Prozent Aufteilung Portfolio', 'wealth-history': 'Rendite Gewinn Entwicklung',
  'market-now': 'Übersicht Stimmung Börse', 'market-indicators': 'Charts Kennzahlen', 'market-forecast': 'Vorhersage Kursziel Wahrscheinlichkeit', coins: 'Steckbrief Research Projekt',
};

const MENU: SearchEntry[] = NAV_AREAS.flatMap((a) => [
  ...a.tabs.map((t) => ({ title: t.label, about: t.about, icon: t.icon, link: linkOf(t), words: WORDS[a.tabs.length > 1 ? `${a.id}-${t.id}` : a.id] })),
  ...(a.sections ?? []).map((s) => ({ title: s.label, about: s.about, icon: s.icon, link: linkOf(a.tabs[0]), fragment: s.fragment, words: WORDS[`${a.id}-${s.id}`] })),
]);

/** Alles, was man in der App finden kann, außer den einzelnen Coins. */
export const ENTRIES: SearchEntry[] = [
  ...MENU,
  { title: 'Passende Börse finden', about: 'Welche Börse oder welcher Broker passt zu mir?', icon: 'travel_explore', link: '/konten/finden', words: 'Empfehlung Vergleich Gebühren MiCA Lizenz Insolvenz Pleite Einlagensicherung sicher günstig Anbieter Broker' },
  { title: 'Marktlage Bitcoin', about: 'Was hilft Bitcoin gerade, was bremst?', icon: 'currency_bitcoin', link: '/markt/bitcoin', words: 'BTC Wale ETF Zinsen Geldmenge Altcoin Season' },
  { title: 'Marktlage OG-Coins', about: 'Wie steht es um Ethereum, XRP und die anderen alten Coins?', icon: 'history_edu', link: '/markt/og-coins', words: 'ETH Litecoin Cardano Dogecoin Urgesteine' },
  { title: 'Marktlage Altcoins', about: 'Wie steht es um die neueren Coins?', icon: 'scatter_plot', link: '/markt/altcoins', words: 'Solana BNB Dominanz Altcoin Season Stablecoins' },
  { title: 'Marktlage Aktien', about: 'Wie laufen die Börsen der Welt?', icon: 'apartment', link: '/markt/aktien', words: 'MSCI World S&P 500 Nasdaq DAX Deutschland Europa USA Schwellenländer ETF VIX' },
  { title: 'Marktlage Rohstoffe', about: 'Wie laufen Gold, Silber und Öl?', icon: 'diamond', link: '/markt/rohstoffe', words: 'Gold Silber Öl Edelmetalle Brent Energie Dollar' },
  view('Meldungen', 'Was ist gerade passiert?', 'newspaper', '/markt', 'meldungen', 'News Nachrichten Telegram X Twitter Watcher Guru'),
  view('Nachrichten und die nächsten Tage', 'Lohnt es sich, auf eine Meldung sofort zu reagieren?', 'newspaper', FORECAST, 'ueberblick', 'News Reaktion Kurssprung Absturz kurzfristig Trend'),
  view('Große Anleger und Wale', 'Kaufen Fonds, Firmen und Wale?', 'groups', '/markt/bitcoin', 'investors', 'ETF BlackRock MicroStrategy Strategy Exchange Reserves'),
  view('Geld und Zinsen', 'Wie viel Geld ist im Umlauf, und was kostet es?', 'account_balance', '/markt/bitcoin', 'money', 'Fed Notenbank Geldmenge M2 Leitzins Inflation Liquidität'),
  view('Wirtschaft', 'Wo steht die Konjunktur?', 'factory', '/markt/bitcoin', 'economy', 'Rezession Arbeitslosigkeit Schulden Zinskurve'),
  view('Cycle', 'Wo steht Bitcoin im Vierjahreszyklus?', 'cyclone', INDICATORS, 'zyklus', 'Zyklus Halving Spirale Monthly Returns'),
  view('Valuation', 'Ist Bitcoin teuer oder günstig?', 'sell', INDICATORS, 'bewertung', 'Bewertung Rainbow Chart Balanced Price Regenbogen'),
  view('Trend und Moving Averages', 'Zeigt die Richtung nach oben oder unten?', 'trending_up', INDICATORS, 'trend', 'Durchschnitt 200 Week MA Golden Cross Death Cross'),
  view('Sentiment & Fed', 'Wie gierig sind die Anleger?', 'mood', INDICATORS, 'stimmung', 'Fear & Greed Index Angst Gier Leitzins Bilanz'),
  view('Chartanalyse', 'Welche Muster stecken in den Kerzen?', 'candlestick_chart', INDICATORS, 'muster', 'Patterns Structure Kerzen Unterstützung Widerstand Elliott'),
  view('Liquidations', 'Wo würden gehebelte Wetten geschlossen?', 'local_fire_department', INDICATORS, 'hebel', 'Hebel Leverage Futures Liquidation Heatmap'),
  view('Kaufzonen', 'Welche Kurse waren selten so günstig?', 'shopping_cart', FORECAST, 'kaufen', 'DCA Sparplan einsteigen nachkaufen'),
  view('Kursspannen', 'Wo könnte der Kurs wann stehen?', 'expand', FORECAST, 'spannen', 'Kursziel Wahrscheinlichkeit Hoch Tief'),
  view('Signale für Boden und Top', 'Deutet etwas auf eine Wende hin?', 'notifications_active', FORECAST, 'signale', 'Boden Top verkaufen'),
  view('Zyklus und zermürbende Phasen', 'Wann wären Kauf oder Verkauf nach dem Zyklus günstig?', 'hourglass_top', FORECAST, 'zyklus', 'Korrektur Bullenmarkt Bärenmarkt'),
  view('Einflüsse & KI', 'Was schiebt den Kurs, und was sagt eine KI dazu?', 'auto_awesome', FORECAST, 'gruende', 'Claude Gemini künstliche Intelligenz Analyse'),
  { title: 'Systemstatus', about: 'Laufen Backend und Datenbank?', icon: 'dns', link: '/status', words: 'Fehler Verbindung offline' },
];

const plain = (s: string) => s.toLocaleLowerCase('de').normalize('NFD').replace(/\p{M}/gu, '').replace(/ß/g, 'ss');

/** Passende Einträge, die besten zuerst: Name beginnt so, ein Wort des Namens, Suchwort, dann Teil der Frage. Jedes eingegebene Wort muss vorkommen. */
export function find(entries: readonly SearchEntry[], query: string, limit = 8): SearchEntry[] {
  const wanted = plain(query).split(/\s+/).filter(Boolean);
  if (!wanted.length) return [];
  /** Anteil an einem Punkt: ganzes Wort vor Wortanfang, damit „Gold“ vor „Golden Cross“ steht. */
  const word = (text: string, w: string): number => { const all = text.split(/[\s-]+/); return all.includes(w) ? 1 : all.some((x) => x.startsWith(w)) ? 0.5 : 0; };
  const rate = (e: SearchEntry): number => {
    const [title, words, about] = [plain(e.title), plain(e.words ?? ''), plain(e.about)];
    const each = wanted.map((w) => { const [inTitle, inWords] = [word(title, w), word(words, w)]; return title.startsWith(w) ? 4 + inTitle : inTitle ? 3 + inTitle : inWords ? 2 + inWords : w.length > 2 && `${title} ${words} ${about}`.includes(w) ? 1 : 0; });
    return each.includes(0) ? 0 : each.reduce<number>((a, b) => a + b, 0) / each.length;
  };
  return entries.map((e, i) => ({ e, i, rate: rate(e) })).filter((x) => x.rate > 0).sort((a, b) => b.rate - a.rate || a.i - b.i).slice(0, limit).map((x) => x.e);
}
