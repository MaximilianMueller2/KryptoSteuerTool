import { Params } from '@angular/router';
import { NAV_AREAS, linkOf, queryOf, titleOf } from '../navigation/areas';
import { WORDS_LIST } from '../words/glossary';

/** Ein Ziel der Suche. `words`: Begriffe, unter denen jemand danach sucht, ohne den Namen der Seite zu kennen. */
export interface SearchEntry { title: string; about: string; icon: string; link: string; query?: Params; fragment?: string; words?: string; action?: 'text-size' | 'ai'; /** Erklärung eines Worts: steht hinter den Seiten, die dazu passen. */ word?: boolean }

const view = (title: string, about: string, icon: string, link: string, ansicht: string, words = ''): SearchEntry => ({ title, about, icon, link, query: { ansicht }, words });
const [INDICATORS, FORECAST] = ['/markt/krypto/indikatoren', '/markt/krypto/prognose'];

/** Suchwörter zu den Seiten des Menüs, nach der Kennung ihres Eintrags. */
const WORDS: Record<string, string> = {
  accounts: 'Börse Broker Wallet Bitget Bitvavo Bybit Trade Republic Scalable API Key verbinden Anmeldung Guthaben Kontostand', 'accounts-upload': 'CSV Export Datei ZIP Import Transaktionen Buchungen Ordner Depot Handy OneDrive', 'wealth-holdings': 'Haltefrist steuerfrei ein Jahr FIFO',
  'tax-overview': 'Schritte Steuerjahr Report Finanzamt', 'tax-check': 'Gewinn Verlust FIFO Kurse fehlen Krypto-Report PDF Verlustvortrag Staking', 'tax-securities': 'Wertpapiere ETF Dividende Kapitalertragsteuer Abgeltungsteuer Vorabpauschale Teilfreistellung Verlusttopf Freistellungsauftrag Verlustbescheinigung Split Bezugsrechte Broker Trade Republic Scalable', 'tax-return': 'ELSTER Erstattung Lohn Gehaltsabrechnung Lohnsteuerbescheinigung Werbungskosten Profil Steuer-ID Steuerbescheid Einspruchsfrist Belege Spendenquittung',
  'wealth-total': 'Cockpit Gesamtwert Portfolio Depot Besitz', 'wealth-reach': 'Gegenwert Größenvergleich Größenordnung viel wenig leben ohne Einkommen Monate Jahre Ausgaben', 'wealth-shares': 'Kreisdiagramm Prozent Aufteilung Portfolio', 'wealth-depot': 'ETF Fonds Überschneidung doppelt Klumpenrisiko Diversifikation Streuung Branchen Länder Aktien Look-through',
  'wealth-places': 'Broker Börse Bank Wallet Konto Ort Aufteilung Stand aktuell live alle Konten',
  'wealth-cash-flow': 'Einnahmen Ausgaben Dividenden Zinsen Gebühren Sparquote Einzahlungen Cashflow Haushaltsbuch monatlich',
  'wealth-history': 'Rendite Gewinn Entwicklung',
  'plan-now': 'Freies Geld Fahrplan Gehaltskonto Hauptkonto',
  'plan-spending': 'Haushaltsbuch Budget Kategorien Einkäufe Lebensmittel Miete Bankkonto Girokonto Händler sparen gespart Tagesgeld',
  'market-knowledge': 'Grundlagen Wissen anlegen investieren Aktien ETF Anleihen Tagesgeld Rendite Risiko Rückschlag Verlust Geschichte Sparplan Einmalanlage Raten Altersvorsorge Vermögensaufbau',
  'market-overview': 'Marktlage Übersicht Stimmung Börse Vergleich',
  'crypto-now': 'Bitcoin BTC Wale ETF Zinsen Geldmenge Altcoin Season', 'crypto-indicators': 'Bitcoin Charts Kennzahlen', 'crypto-forecast': 'Vorhersage Kursziel Wahrscheinlichkeit', 'crypto-coins': 'Steckbrief Research Projekt',
  'stocks-now': 'MSCI World ACWI S&P 500 Nasdaq 100 DAX Dow Jones Russell 2000 MDAX TecDAX EURO STOXX 50 STOXX 600 FTSE 100 CAC 40 SMI ATX AEX IBEX Nikkei 225 ETF VIX Börsen Länder USA Kanada Europa Deutschland Frankreich Großbritannien Schweiz Niederlande Italien Spanien Schweden Japan China Indien Taiwan Südkorea Hongkong Australien Schwellenländer Brasilien Mexiko Südafrika Österreich Belgien Dänemark Finnland Singapur Israel Saudi-Arabien',
  'stocks-check': 'Einzelaktie Aktienanalyse Fundamentalanalyse Umsatz Gewinn KGV P/E Marge Schulden Bewertung SEC Unternehmen Firma',
  'stocks-indicators': 'RSI MACD Bollinger Bands Moving Average 200 Golden Cross Mayer Multiple Drawdown Volatilität Monthly Returns MSCI World S&P 500 Nasdaq DAX Dow Jones Russell 2000 MDAX TecDAX EURO STOXX 50 STOXX 600 FTSE 100 CAC 40 SMI ATX AEX IBEX Nikkei 225',
  'commodities-indicators': 'RSI MACD Bollinger Bands Moving Average 200 Golden Cross Mayer Multiple Drawdown Volatilität Gold Silber Öl',
  'stocks-forecast': 'Vorhersage Kursziel Wahrscheinlichkeit Spanne Kaufzone MSCI World S&P 500 Nasdaq DAX Dow Jones Russell 2000 MDAX TecDAX EURO STOXX 50 STOXX 600 FTSE 100 CAC 40 SMI ATX AEX IBEX Nikkei 225',
  'commodities-forecast': 'Vorhersage Kursziel Wahrscheinlichkeit Spanne Kaufzone Gold Silber Öl',
  'commodities-now': 'Gold Silber Platin Palladium Öl Brent Erdgas Kupfer Aluminium Weizen Mais Sojabohnen Kaffee Kakao Zucker Edelmetalle Energie Landwirtschaft Dollar',
};

const MENU: SearchEntry[] = NAV_AREAS.flatMap((a) => [
  ...a.tabs.map((t) => ({ title: titleOf(t), about: t.about, icon: t.icon, link: linkOf(t), query: queryOf(t), words: WORDS[a.tabs.length > 1 || a.classes ? `${a.id}-${t.id}` : a.id] })),
  ...(a.classes ?? []).flatMap((c) => c.tabs.map((t) => ({ title: titleOf(t), about: t.about, icon: t.icon, link: linkOf(t), words: WORDS[`${c.id}-${t.id}`] }))),
  ...(a.sections ?? []).map((s) => ({ title: s.label, about: s.about, icon: s.icon, link: linkOf(a.tabs[0]), fragment: s.fragment, words: WORDS[`${a.id}-${s.id}`] })),
]);

/** Alles, was man in der App finden kann, außer den einzelnen Coins. */
export const ENTRIES: SearchEntry[] = [
  ...MENU,
  { title: 'Passende Börse finden', about: 'Welche Börse oder welcher Broker kann, was ich brauche?', icon: 'travel_explore', link: '/konten/finden', words: 'Vergleich Gebühren MiCA Lizenz Insolvenz Pleite Einlagensicherung sicher günstig Anbieter Broker' },
  { title: 'Hilfe zu deinen Konten', about: 'Woher bekomme ich die Datei, und was passiert beim Verbinden?', icon: 'help_outline', link: '/konten/hilfe', words: 'Anleitung Export CSV API Key Schlüssel Scalable Trade Republic Enable Banking trennen Seed Adresse' },
  { title: 'Marktlage ältere Coins', about: 'Wie steht es um Ethereum, XRP und die anderen alten Coins?', icon: 'history_edu', link: '/markt/krypto/lage/og-coins', words: 'OG-Coins Altcoins ETH Litecoin Cardano Dogecoin Urgesteine' },
  { title: 'Marktlage neuere Coins', about: 'Wie steht es um die neueren Coins?', icon: 'scatter_plot', link: '/markt/krypto/lage/altcoins', words: 'Altcoins Solana BNB Dominanz Altcoin Season Stablecoins' },
  view('Ein Aktienmarkt genau', 'Woher kam die Entwicklung, und was steckt drin?', 'pie_chart', '/markt/aktien/lage', 'genau', 'Steckbrief Termine Fed EZB Zinsentscheid Währung Wechselkurs Ausschüttungen Dividende größte Firmen Branchen Inflation Arbeitslosigkeit OECD ETF Zusammensetzung'),
  view('Aktienmärkte vergleichen', 'Welche Länder sind stark, günstig oder gehen eigene Wege?', 'table_chart', '/markt/aktien/lage', 'vergleich', 'Dividendenrendite Zinsen Korrelation Gleichlauf Tabelle Länder'),
  view('Ein Rohstoff genau', 'Woher kam die Entwicklung, und wie voll sind die Lager?', 'inventory_2', '/markt/rohstoffe/lage', 'genau', 'Steckbrief Termine OPEC Lagerbestände Öllager Gasspeicher Vorräte Ernte EIA USDA Dollar'),
  view('Rohstoffe vergleichen', 'Welche Rohstoffe sind gerade stark?', 'table_chart', '/markt/rohstoffe/lage', 'vergleich', 'Trend Tabelle Jahreshoch'),
  { title: 'Krisen-Barometer', about: 'Wie groß ist die Gefahr eines Absturzes?', icon: 'crisis_alert', link: '/markt/aktien/lage/krisen', words: 'Crash Krise Absturz Risiko 2008 Rezession Krieg Weltlage Tacho Black Swan Schwarzer Schwan' },
  view('Frühwarn-Score der Aktienmärkte', 'Wie viele Messwerte sind auffällig?', 'speed', '/markt/aktien/lage/krisen', 'ueberblick', 'Credit-to-GDP Gap Debt Service Ratio Credit Spreads MOVE Bank CDS CAPE VIX CISS Margin Debt'),
  view('Vergleich mit früheren Krisen', 'Sieht es aus wie vor 2000, 2008 oder 2020?', 'compare', '/markt/aktien/lage/krisen', 'krisen', 'Dotcom Finanzkrise Corona Backtest'),
  view('Stresstest', 'Was, wenn etwas kommt, das niemand kennt?', 'crisis_alert', '/markt/aktien/lage/krisen', 'stresstest', 'Schock Szenario Verlust Aktien Gold Öl Anleihen'),
  view('Dein Monat und deine Reserve', 'Wie verteilt sich mein Einkommen, und was bleibt übrig?', 'payments', '/finanzplan', 'ueberblick', 'Budget Einkommen Gehalt Netto übrig freies Geld Notgroschen Rücklage Sparquote Haushalt Anteile Verteilung'),
  view('Deine Finanzen im Check', 'Was ist in meinen Finanzen gerade dran?', 'route', '/finanzplan', 'ueberblick', 'Fahrplan Finanz-Check nächster Schritt Schwachstellen Plan verbessern Überblick'),
  view('Bin ich abgesichert?', 'Welche Versicherungen habe ich, und was zahle ich dafür?', 'shield', '/finanzplan', 'absichern', 'Versicherung Haftpflicht Berufsunfähigkeit Risikoleben Hausrat'),
  view('Was war das?', 'Welche Ausgaben kennt die App nicht?', 'help', '/finanzplan', 'ungeklaert', 'ungeklärt nicht zugeordnet unbekannte Zahlung Abbuchung Kategorie zuordnen umbenennen PayPal Klarna'),
  view('Wohin geht mein Geld?', 'Wie viel gebe ich im Monat aus, und wofür?', 'receipt', '/finanzplan', 'ausgaben', 'Ausgaben Kategorien Monatsvergleich Jahresübersicht Prozent Anteile'),
  view('Abos und feste Kosten', 'Was wird regelmäßig abgebucht?', 'event_repeat', '/finanzplan', 'regelmaessig', 'Abonnement Vertrag Verträge Fixkosten Lastschrift Preiserhöhung doppelt bezahlt Versicherung kündigen Netflix Spotify'),
  view('Was lege ich zurück?', 'Wie viel spare ich, und halte ich meine Sparrate?', 'speed', '/finanzplan', 'sparrate', 'Sparrate Sparquote Sparziel Barometer Tacho Dauerauftrag Überweisung Depot zurücklegen'),
  view('Wo kann ich weniger ausgeben?', 'Wo kann ich sparen, und was brächte es in den nächsten Monaten?', 'payments', '/finanzplan', 'sparen', 'Sparen Vorschläge Vorhersage Prognose Vorschau Vorher Nachher Optimierung Gewohnheiten Zigaretten Tabak Lieferdienst senken Gebühren Funding Freistellungsauftrag Sparer-Pauschbetrag kündigen vergleichen Dispo'),
  view('Wofür spare ich?', 'Welche Ziele habe ich, und was kommt zuerst?', 'flag', '/finanzplan', 'ziele', 'Sparziele Ziel Urlaub Auto Anzahlung Termin Reihenfolge Notgroschen Rücklage Kredit Schulden tilgen Sondertilgung abbauen umschulden'),
  view('Kann ich mir das leisten?', 'Wie entwickelt sich mein Guthaben?', 'shopping_cart', '/finanzplan', 'leisten', 'Prognose Liquidität Was wäre wenn What-if Kauf Anschaffung Kredit Rate Elternzeit Zukunft planen'),
  view('Eigene Frage an eine KI', 'Was sagt eine KI zu meinen Finanzen?', 'manage_search', '/finanzplan', 'frage', 'Gemini künstliche Intelligenz Berater Assistent Einwilligung Datenschutz widerrufen ausschalten'),
  view('Wie war der Monat?', 'Was blieb übrig, und was war anders als sonst?', 'calendar_month', '/finanzplan', 'monat', 'Rückblick Monatsbericht Monatsabschluss Bilanz Vormonat Einnahmen Ausgaben Vergleich'),
  view('Wie war das Jahr?', 'Was kam im Jahr herein, was ging hinaus, und was war anders als im Vorjahr?', 'calendar_month', '/finanzplan', 'jahr', 'Jahresrückblick Jahresbericht Jahreshistorie Jahresvergleich Vorjahr Historie alle Jahre'),
  view('Komme ich voran?', 'Wie hat sich mein Vermögen entwickelt, und was sollte ich regelmäßig ansehen?', 'event_available', '/finanzplan', 'kontrolle', 'Kontrolle Prüftermin Fortschritt Vermögensentwicklung Jahresgespräch Controlling Erinnerung'),
  view('Meldungen', 'Was ist gerade passiert?', 'newspaper', '/markt', 'meldungen', 'News Nachrichten Telegram X Twitter Watcher Guru Bloomberg Fed EZB Notenbank'),
  view('Nachrichten und die nächsten Tage', 'Was wird gemeldet, und was tat der Kurs danach?', 'newspaper', FORECAST, 'ueberblick', 'News Reaktion Kurssprung Absturz kurzfristig Trend'),
  view('Große Anleger und Wale', 'Kaufen Fonds, Firmen und Wale?', 'groups', '/markt/krypto/lage', 'investors', 'ETF BlackRock MicroStrategy Strategy Exchange Reserves'),
  view('Geld und Zinsen', 'Wie viel Geld ist im Umlauf, und was kostet es?', 'account_balance', '/markt/krypto/lage', 'money', 'Fed Notenbank Geldmenge M2 Leitzins Inflation Liquidität'),
  view('Wirtschaft', 'Wo steht die Konjunktur?', 'factory', '/markt/krypto/lage', 'economy', 'Rezession Arbeitslosigkeit Schulden Zinskurve'),
  view('Zyklus von Bitcoin', 'Wo steht Bitcoin im Vierjahreszyklus?', 'cyclone', INDICATORS, 'zyklus', 'Cycle Halving Spirale Monthly Returns'),
  { ...view('Bewertung von Bitcoin', 'Ist Bitcoin teuer oder günstig?', 'sell', INDICATORS, 'bewertung', 'Valuation Rainbow Chart Balanced Price Regenbogen'), query: { ansicht: 'bewertung', coin: 'BTC' } },
  view('Trend und Moving Averages', 'Zeigt die Richtung nach oben oder unten?', 'trending_up', INDICATORS, 'trend', 'Durchschnitt 200 Week MA Golden Cross Death Cross'),
  view('RSI, MACD und Bollinger Bands', 'Wie viel Schwung steckt im Kurs, und ist er übertrieben?', 'speed', INDICATORS, 'momentum', 'Momentum überkauft überverkauft Relative Strength Index'),
  view('Trefferquote der Signale', 'Welche bekannten Signale halfen früher wirklich?', 'fact_check', INDICATORS, 'bilanz', 'Zeugnis Track Record Rückrechnung Golden Cross RSI Mayer Multiple'),
  view('Stimmung und Notenbank', 'Wie gierig sind die Anleger?', 'mood', INDICATORS, 'stimmung', 'Sentiment Fear & Greed Index Angst Gier Leitzins Bilanz'),
  view('Chartanalyse', 'Welche Muster stecken in den Kerzen?', 'candlestick_chart', INDICATORS, 'muster', 'Patterns Structure Kerzen Unterstützung Widerstand Elliott'),
  view('Gehebelte Wetten', 'Wo würden gehebelte Wetten geschlossen?', 'local_fire_department', INDICATORS, 'hebel', 'Hebel Leverage Futures Liquidation Liquidations Heatmap'),
  view('Günstige Zonen', 'Welche Kurse waren selten so günstig?', 'payments', FORECAST, 'kaufen', 'Kaufzone DCA'),
  view('Kursspannen', 'Wo könnte der Kurs wann stehen?', 'expand', FORECAST, 'spannen', 'Kursziel Wahrscheinlichkeit Hoch Tief'),
  view('Signale für Boden und Top', 'Deutet etwas auf eine Wende hin?', 'notifications_active', FORECAST, 'signale', 'Boden Top verkaufen'),
  view('Zyklus und zermürbende Phasen', 'Wo lägen Tief und Hoch nach dem Zyklus?', 'hourglass_top', FORECAST, 'zyklus', 'Korrektur Bullenmarkt Bärenmarkt'),
  { title: 'Prognose mit KI prüfen', about: 'Was sagt eine KI zu aktuellen Ereignissen?', icon: 'manage_search', link: FORECAST, query: { coin: 'BTC', ki: 'offen' }, words: 'Gemini künstliche Intelligenz Analyse genauer API Key' },
  { title: 'Kursprognose Aktien mit KI prüfen', about: 'Was ändern Gewinne, Zinsen und Zölle an der Prognose?', icon: 'manage_search', link: '/markt/aktien/prognose', query: { ki: 'offen' }, words: 'Gemini künstliche Intelligenz Analyse Aktienmarkt Zölle' },
  { title: 'Kursprognose Rohstoffe mit KI prüfen', about: 'Was ändern Förderung, Lager und Wetter an der Prognose?', icon: 'manage_search', link: '/markt/rohstoffe/prognose', query: { ki: 'offen' }, words: 'Gemini künstliche Intelligenz Analyse OPEC' },
  view('Einflüsse', 'Was schiebt den Kurs?', 'tune', FORECAST, 'gruende', 'Treiber Faktoren Fed Wale Bewertung'),
  view('Bewertung von Aktien', 'Sind Aktien gemessen an Gewinnen und Wirtschaft teuer?', 'sell', '/markt/aktien/indikatoren', 'bewertung', 'Valuation Buffett Indicator CAPE Shiller KGV P/E Equity Risk Premium Dividend Yield Dividendenrendite'),
  view('Stimmung am Aktienmarkt', 'Wie ängstlich oder gierig sind die Anleger?', 'mood', '/markt/aktien/indikatoren', 'stimmung', 'Sentiment VIX Fear Greed Angst Gier Credit Spread Stimmung'),
  view('Wirtschaft und Aktien', 'Was machen Zinsen, Inflation und Arbeitsmarkt?', 'account_balance', '/markt/aktien/indikatoren', 'makro', 'Macro Yield Curve Zinskurve Interest Rates Sahm Rule Rezession'),
  view('Chartanalyse Aktien', 'Welche Muster stecken in den Kerzen eines Aktienmarkts?', 'candlestick_chart', '/markt/aktien/indikatoren', 'muster', 'Patterns Structure Kerzen Unterstützung Widerstand S&P 500 Nasdaq Japan'),
  view('Monate im Vergleich: Aktien', 'Welche Monate liefen früher gut?', 'calendar_month', '/markt/aktien/indikatoren', 'monate', 'Seasonality Winterhalbjahr Sell in May Saison Monthly Returns'),
  view('Bewertung von Rohstoffen', 'Ist ein Rohstoff nach Abzug der Inflation teuer?', 'sell', '/markt/rohstoffe/indikatoren', 'bewertung', 'Valuation Real Price Gold/Silver Ratio Gold Silber Verhältnis'),
  view('Stimmung bei Rohstoffen', 'Worauf setzen die großen Spekulanten?', 'mood', '/markt/rohstoffe/indikatoren', 'stimmung', 'Sentiment COT Commitments of Traders CFTC Positionen Implied Volatility'),
  view('Wirtschaft und Rohstoffe', 'Was machen Zinsen, US-Dollar und Inflation?', 'account_balance', '/markt/rohstoffe/indikatoren', 'makro', 'Macro Real Yield Realzins Dollar Copper/Gold Ratio'),
  view('Chartanalyse Rohstoffe', 'Welche Muster stecken in den Kerzen von Gold, Öl und Co.?', 'candlestick_chart', '/markt/rohstoffe/indikatoren', 'muster', 'Patterns Structure Kerzen Unterstützung Widerstand Gold Silber Kupfer'),
  view('Monate im Vergleich: Rohstoffe', 'Welche Monate liefen früher gut?', 'calendar_month', '/markt/rohstoffe/indikatoren', 'monate', 'Seasonality Saison Monthly Returns Heizperiode Ernte'),
  { title: 'KI einschalten', about: 'Wo schalte ich die KI für die ganze App ein oder aus?', icon: 'manage_search', link: '/', words: 'API Key künstliche Intelligenz Google einrichten verbinden trennen entfernen Gemini Schlüssel Einwilligung', action: 'ai' },
  { title: 'Schriftgröße', about: 'Ist die Schrift zu klein?', icon: 'format_size', link: '/', words: 'Schrift größer kleiner Text lesen Zoom Augen Brille Darstellung Einstellungen', action: 'text-size' },
  { title: 'Über die App', about: 'Was leistet die App, und wofür bin ich selbst verantwortlich?', icon: 'info', link: '/ueber', words: 'Haftung Hinweise Impressum AGB Quellen Lizenz Steuerberatung Anlageberatung KI Verantwortung Datenquellen' },
  { title: 'Deine Daten', about: 'Was weiß die App über mich, und wer sieht etwas davon?', icon: 'lock', link: '/daten', words: 'Datenschutz DSGVO Datenschutzerklärung löschen Export mitnehmen Widerruf Schlüssel API Key Sicherheit Verschlüsselung Backup Privatsphäre' },
  { title: 'Begriffe einfach erklärt', about: 'Was bedeuten die Fachwörter?', icon: 'info', link: '/begriffe', words: 'Glossar Lexikon Wörterbuch Erklärung Bedeutung Abkürzung' },
  { title: 'Systemstatus', about: 'Laufen Backend und Datenbank?', icon: 'dns', link: '/status', words: 'Fehler Verbindung offline' },
  ...WORDS_LIST.map((w): SearchEntry => ({ title: w.term, about: w.text, icon: 'info', link: '/begriffe', query: { wort: w.id }, words: w.also, word: true })),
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
    return each.includes(0) ? 0 : (each.reduce<number>((a, b) => a + b, 0) / each.length) * (e.word ? 0.5 : 1);
  };
  return entries.map((e, i) => ({ e, i, rate: rate(e) })).filter((x) => x.rate > 0).sort((a, b) => b.rate - a.rate || a.i - b.i).slice(0, limit).map((x) => x.e);
}
