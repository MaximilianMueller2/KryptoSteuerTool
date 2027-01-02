/** Ein Fachwort in einfachen Worten. `also`: andere Namen und Schreibweisen für die Suche; `link`: wo es in der App vorkommt. */
export interface Word { id: string; term: string; text: string; also?: string; link?: string; query?: Record<string, string> }
export interface WordGroup { title: string; words: Word[] }

const INDICATORS = '/markt/krypto/indikatoren';
const w = (id: string, term: string, text: string, also = '', link?: string, ansicht?: string): Word => ({ id, term, text, also, link, query: ansicht ? { ansicht } : undefined });

/** Alle Fachwörter, die auf den Seiten stehen. Nur Erklärungen, nie ein Rat: Die Liste ist für alle gleich. */
export const GLOSSARY: WordGroup[] = [
  {
    title: 'Steuer',
    words: [
      w('haltefrist', 'Haltefrist', 'Liegt zwischen Kauf und Verkauf eines Coins mehr als ein Jahr, ist der Gewinn nach heutigem Recht steuerfrei.', 'Spekulationsfrist', '/cockpit', 'bestand'),
      w('freigrenze', 'Freigrenze', 'Bleibt ein Betrag darunter, zahlst du nichts. Liegt er darauf oder darüber, zählt alles, nicht nur der Teil darüber.', '1.000 Euro'),
      w('fifo', 'FIFO', 'Verkauft gilt immer das, was du zuerst gekauft hast. Die Abkürzung steht für „first in, first out“.', 'Verbrauchsfolge'),
      w('verlustvortrag', 'Verlustvortrag', 'Ein Verlust aus einem früheren Jahr, den das Finanzamt festgestellt hat und der spätere Gewinne mindert.'),
      w('pauschbetrag', 'Sparer-Pauschbetrag', 'So viel Kapitalerträge bleiben im Jahr steuerfrei: 1.000 € je Person. Ein Freistellungsauftrag sagt der Bank, dass sie ihn gleich berücksichtigt.', 'Freistellungsauftrag'),
      w('teilfreistellung', 'Teilfreistellung', 'Ein Teil des Gewinns mit Fonds bleibt steuerfrei, bei Aktienfonds 30 %. Der Fonds hat selbst schon Steuern gezahlt.', '', '/steuer/wertpapiere'),
      w('vorabpauschale', 'Vorabpauschale', 'Ein angenommener Ertrag bei Fonds, die ihre Erträge behalten. Er zählt jedes Jahr und wird beim Verkauf wieder abgezogen.', '', '/steuer/wertpapiere'),
      w('elster', 'ELSTER', 'Der Weg der Finanzverwaltung, eine Steuererklärung im Internet abzugeben.', 'Mein ELSTER', '/steuererklaerung'),
    ],
  },
  {
    title: 'Konten und Coins',
    words: [
      w('wallet', 'Wallet', 'Eine digitale Geldbörse, in der du Coins selbst verwahrst statt bei einer Börse.', 'Geldbörse Ledger'),
      w('schluessel', 'API-Schlüssel', 'Ein Zugang nur für Programme. Damit liest die App deine Börse, ohne dein Passwort zu kennen. Leserechte genügen, Handeln und Auszahlen bleiben gesperrt.', 'API Key', '/konten/hilfe'),
      w('stablecoin', 'Stablecoin', 'Ein Coin, der immer gleich viel wert sein soll wie eine Währung, meist ein Dollar.', 'USDT USDC Tether'),
      w('altcoins', 'Altcoins', 'Alle Coins außer Bitcoin. Die App trennt sie in ältere (Ethereum, XRP) und neuere (Solana, BNB).', 'OG-Coins Alternative', '/markt/krypto/lage/altcoins'),
      w('staking', 'Staking', 'Coins festlegen, damit sie ein Netz absichern, und dafür neue Coins bekommen.', 'Lending Earn'),
      w('wale', 'Wale', 'Anleger mit sehr vielen Coins. Ihre Käufe und Verkäufe können den Kurs bewegen.', 'Whales'),
      w('halving', 'Halving', 'Etwa alle vier Jahre halbiert sich, wie viele neue Bitcoin entstehen.', 'Halbierung', INDICATORS, 'zyklus'),
      w('futures', 'Futures', 'Wetten auf einen Kurs mit geliehenem Geld. Gewinn und Verlust fallen dadurch viel größer aus.', 'Terminkontrakt Perpetual', '/cockpit', 'bestand'),
      w('hebel', 'Hebel', 'Mit Hebel 10 bewegt jeder Euro zehn Euro: Steigt der Kurs um 1 %, gewinnst du 10 %. Fällt er um 10 %, ist alles weg.', 'Leverage gehebelt'),
      w('liquidation', 'Liquidation', 'Die Börse schließt eine gehebelte Wette zwangsweise, sobald der Einsatz aufgebraucht ist.', 'Liquidations', INDICATORS, 'hebel'),
      w('funding', 'Funding', 'Eine Gebühr, die sich die beiden Seiten einer Futures-Wette alle paar Stunden zahlen.', 'Funding Rate'),
    ],
  },
  {
    title: 'Geld und Vermögen',
    words: [
      w('nettovermoegen', 'Nettovermögen', 'Alles, was du besitzt, abzüglich deiner Schulden.', '', '/cockpit'),
      w('sparrate', 'Sparrate', 'Der Teil deines Einkommens, den du nicht ausgibst.', 'Sparquote', '/finanzplan', 'sparrate'),
      w('reserve', 'Reserve', 'Geld für Unerwartetes, schnell erreichbar. Die App misst sie in Monaten, die du davon leben könntest.', 'Notgroschen Rücklage', '/finanzplan', 'ueberblick'),
      w('etf', 'ETF', 'Ein Fonds, der viele Aktien auf einmal enthält und an der Börse gehandelt wird. Meist bildet er einen Index nach.', 'Indexfonds'),
      w('index', 'Index', 'Eine feste Liste von Aktien, deren Kurse zusammengerechnet werden, etwa die 40 größten deutschen im DAX.', 'DAX MSCI World'),
      w('rendite', 'Rendite', 'Was eine Anlage im Jahr gebracht hat, in Prozent des Einsatzes.', 'Performance', '/cockpit', 'verlauf'),
      w('rueckschlag', 'Drawdown', 'Der Rückgang seit dem letzten Hoch. −30 % heißt: Der Kurs steht 30 % unter seinem Höchststand.', 'Rückschlag Verlust'),
      w('volatility', 'Volatility', 'Wie stark ein Kurs schwankt. 20 % im Jahr sind für Aktien üblich, Bitcoin schwankt oft mehr als doppelt so stark.', 'Volatilität Schwankung'),
    ],
  },
  {
    title: 'Charts und Signale',
    words: [
      w('ma', 'Moving Average (MA)', 'Der Durchschnittskurs der letzten Tage oder Wochen. „200-Day MA“ ist der Schnitt der letzten 200 Tage. Steht der Kurs darüber, gilt der Trend als aufwärts.', 'gleitender Durchschnitt 50-Day 200-Week', INDICATORS, 'trend'),
      w('golden-cross', 'Golden Cross', 'Der Schnitt der letzten 50 Tage steigt über den der letzten 200 Tage. Das Gegenteil heißt Death Cross.', 'Death Cross', INDICATORS, 'trend'),
      w('rsi', 'RSI', 'Zeigt von 0 bis 100, wie einseitig es zuletzt auf oder ab ging. Über 70 gilt als überkauft, unter 30 als überverkauft.', 'Relative Strength Index', INDICATORS, 'momentum'),
      w('macd', 'MACD', 'Vergleicht einen schnellen mit einem langsamen Durchschnitt und zeigt so, ob der Schwung zunimmt oder nachlässt.', '', INDICATORS, 'momentum'),
      w('bollinger', 'Bollinger Bands', 'Ein Band um den Durchschnittskurs. Ganz oben oder unten im Band ist der Kurs ungewöhnlich weit gelaufen.', '', INDICATORS, 'momentum'),
      w('mayer', 'Mayer Multiple', 'Der Kurs geteilt durch seinen Schnitt der letzten 200 Tage. 2 heißt: doppelt so hoch.', '', INDICATORS, 'bewertung'),
      w('rainbow', 'Rainbow Chart', 'Ordnet den Bitcoin-Kurs in farbige Bänder von sehr günstig bis überhitzt, gemessen an seinem langen Wachstum.', 'Regenbogen', INDICATORS, 'bewertung'),
      w('mvrv', 'MVRV Ratio', 'Vergleicht den Kurs mit dem Preis, zu dem die Coins im Schnitt zuletzt den Besitzer wechselten. Über 1 liegen die Besitzer im Schnitt im Plus.', 'Realized Price Einstandskurs', '/markt/krypto/lage', 'valuation'),
      w('fear-greed', 'Fear & Greed Index', 'Misst die Stimmung von 0 (große Angst) bis 100 (große Gier). Quelle: alternative.me.', 'Angst Gier', INDICATORS, 'stimmung'),
      w('dominance', 'Bitcoin Dominance', 'Welcher Anteil am Wert aller Coins auf Bitcoin entfällt.', 'Dominanz', '/markt/krypto/lage/altcoins'),
      w('support', 'Support & Resistance', 'Kurse, an denen es früher oft drehte: unten die Unterstützung, oben der Widerstand.', 'Unterstützung Widerstand', INDICATORS, 'muster'),
      w('track-record', 'Trefferquote', 'Wie oft ein Signal oder eine Prognose früher stimmte. Die App rechnet das mit dem damaligen Wissen nach und zeigt es auch, wenn es schlecht ausfiel.', 'Track Record Backtest Zeugnis Rückrechnung', INDICATORS, 'bilanz'),
    ],
  },
  {
    title: 'Wirtschaft und Börse',
    words: [
      w('fed', 'Fed', 'Die Notenbank der USA. Ihr Leitzins (Fed Funds Rate) bestimmt, wie teuer geliehenes Geld ist. In Europa macht das die EZB.', 'Leitzins Fed Funds Rate EZB Notenbank'),
      w('kgv', 'KGV und CAPE', 'Der Kurs geteilt durch den Gewinn je Aktie. CAPE nimmt den Gewinn im Schnitt der letzten zehn Jahre. Je höher, desto teurer.', 'P/E Shiller Bewertung', '/markt/aktien/indikatoren', 'bewertung'),
      w('vix', 'VIX', 'Wie starke Schwankungen die Börse in den nächsten 30 Tagen erwartet. Hohe Werte bedeuten Nervosität.', 'Volatility Index Angstbarometer', '/markt/aktien/indikatoren', 'stimmung'),
      w('zinskurve', 'Zinskurve', 'Der Abstand zwischen langen und kurzen Zinsen. Liegen die kurzen höher, kam danach früher oft ein Abschwung.', 'Yield Curve', '/markt/aktien/indikatoren', 'makro'),
      w('spread', 'Kreditaufschlag', 'Wie viel mehr Zinsen Firmen zahlen müssen als der Staat. Steigt er, werden Geldgeber vorsichtig.', 'Credit Spread'),
      w('rezession', 'Rezession', 'Die Wirtschaft schrumpft über mehrere Monate.', 'Abschwung'),
      w('black-swan', 'Black Swan', 'Ein Ereignis, mit dem kaum jemand rechnet und das riesige Folgen hat. Niemand kann es vorhersagen. Das Krisen-Barometer misst deshalb nur bekannte Warnzeichen.', 'Schwarzer Schwan', '/markt/aktien/lage/krisen'),
    ],
  },
];

export const WORDS_LIST: Word[] = GLOSSARY.flatMap((g) => g.words);
