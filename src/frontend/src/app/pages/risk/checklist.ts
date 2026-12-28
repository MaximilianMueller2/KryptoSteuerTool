/** Wie ein Punkt abgedeckt ist: selbst gemessen, durch etwas Verwandtes ersetzt, von der KI nachgesehen oder offen. */
export type CheckState = 'measured' | 'proxy' | 'ai' | 'open';

export const CHECK_STATES: Record<CheckState, { word: string; icon: string }> = {
  measured: { word: 'gemessen', icon: 'check_circle' }, proxy: { word: 'durch Ersatz abgedeckt', icon: 'swap_horiz' }, ai: { word: 'sieht die KI nach', icon: 'travel_explore' }, open: { word: 'offen', icon: 'radio_button_unchecked' },
};

export interface CheckItem { name: string; state: CheckState; how: string }
export interface CheckGroup { id: string; name: string; items: CheckItem[] }

const m = (name: string, how: string): CheckItem => ({ name, state: 'measured', how });
const p = (name: string, how: string): CheckItem => ({ name, state: 'proxy', how });
const a = (name: string, how = 'Keine freie Messreihe. Die KI sucht bei „Weltlage“ nach dem aktuellen Wert.'): CheckItem => ({ name, state: 'ai', how });
const o = (name: string, how: string): CheckItem => ({ name, state: 'open', how });

/** Punkte eines Frühwarnsystems. Neue Messwerte in `RiskRules` hier nachtragen. */
export const CHECKLIST: CheckGroup[] = [
  { id: 'debt', name: 'Kredit und Verschuldung', items: [
    m('Credit-to-GDP Gap', 'Selbst gerechnet mit der Methode der Bank für Internationalen Zahlungsausgleich (BIZ).'),
    p('Debt Service Ratio', 'Mit der Formel der BIZ aus Schulden und Marktzinsen genähert, weil der Dienst der BIZ nicht erreichbar war.'),
    m('Private Debt / GDP', 'Grundlage von Credit-to-GDP Gap und Credit Growth.'),
    m('Corporate Leverage', 'Corporate Debt / GDP, Veränderung in drei Jahren.'),
    a('Refinanzierungsbedarf von Unternehmen', 'Keine freie Messreihe. Die KI prüft es bei „Private Kredite“ und „Banken und Immobilien“.'),
    m('Kreditwachstum', 'Credit Growth über drei Jahre.'),
    p('Schwache Kreditqualität', 'Loan Delinquencies: Firmenkredite im Verzug. Eine eigene Reihe für Subprime fehlt.'),
    m('Kreditausfallquoten', 'Loan Delinquencies und Loan Losses.'),
    a('Covenant-Lite-Anteil'),
  ] },
  { id: 'valuation', name: 'Bewertung und Überhitzung', items: [
    p('Shiller CAPE', 'Aus Börsenwert und Gewinnen aller US-Unternehmen statt nur des S&P 500.'),
    m('Buffett Indicator', 'Börsenwert im Verhältnis zur Wirtschaftsleistung.'),
    a('Forward P/E des S&P 500'),
    p('Price-to-Sales Ratio', 'Zurückgerechnet: verlief fast wie der Buffett Indicator, darum nicht doppelt gezählt.'),
    m('Equity Risk Premium', 'Ertrag der Aktien laut Gewinnen minus Zins nach Inflation.'),
    a('Marktkonzentration (Top 10)'),
    m('Gewinne im Verhältnis zu Kursen', 'Prices vs. Earnings: Kurse steigen, Gewinne fallen.'),
    a('Analyst Earnings Revisions'),
    a('Bewertung von KI und Technologie', 'Die KI prüft es bei „Blase bei KI und Technologie“.'),
    m('Margin Debt', 'Kredite der Broker an ihre Kunden, gemessen an der Wirtschaftsleistung.'),
  ] },
  { id: 'stress', name: 'Liquidität und Marktstress', items: [
    m('VIX', 'Schnitt des Monats, ab 25 auffällig.'),
    p('MOVE Index', 'Treasury Volatility: tatsächliche statt erwartete Schwankung der Anleihen. Den MOVE selbst sieht die KI nach.'),
    a('High Yield Credit Spreads', 'Bei FRED gibt es nur noch wenige Jahre, zu kurz zum Zurückrechnen. Die KI sieht den Wert nach.'),
    m('Investment Grade Credit Spreads', 'Credit Spread (Baa) und Excess Bond Premium.'),
    p('Bid-Ask-Spreads', 'Teil der Financial Conditions (NFCI), nicht einzeln.'),
    p('Stress am Repo-Markt und SOFR-Spreads', 'Funding Spread und NFCI. SOFR gibt es erst seit 2018, zu kurz zum Zurückrechnen.'),
    p('Liquidität am US-Treasury-Markt', 'Bid-to-Cover der Auktionen und Treasury Volatility.'),
    a('Mittelabflüsse aus Fonds'),
    p('Marktliquidität und Handelsvolumen', 'NFCI und CISS fassen Liquidität vieler Märkte zusammen.'),
  ] },
  { id: 'banks', name: 'Banken und Finanzsystem', items: [
    p('Bank CDS Spreads', 'Bank Stress (Euro) aus dem Stressindex der EZB und Funding Spread. Die CDS selbst sieht die KI nach.'),
    a('CET1 Capital Ratio'),
    p('Non-Performing Loans', 'Loan Delinquencies. Einzelne Banken sieht die KI nach.'),
    p('Loan Loss Provisions', 'Loan Losses: tatsächlich abgeschriebene Kredite.'),
    m('Deposit Outflows', 'Bank Deposits, Veränderung in einem Jahr.'),
    m('Bank Lending Standards', 'Umfrage der US-Notenbank unter Banken.'),
    a('Shadow Banking Leverage', 'Die KI prüft es bei „Private Kredite“ und „Hebel und Zwangsverkäufe“.'),
    a('Private-Credit-Risiken', 'Die KI prüft es bei „Private Kredite“.'),
    a('Verflechtungen zwischen Banken und Nichtbanken', 'Die KI prüft es bei „Banken und Immobilien“ und „Private Kredite“.'),
    m('Refinanzierung von Banken', 'Funding Spread: Zins kurzer Bankpapiere minus Staatspapiere.'),
  ] },
  { id: 'state', name: 'Staatsschulden und Anleihen', items: [
    m('US Debt-to-GDP', 'Veränderung in drei Jahren. Als Vorzeichen half das nicht.'),
    m('US 10Y Treasury Yield', 'Anstieg in einem Jahr.'),
    p('US 30Y Treasury Yield', 'Läuft fast gleich mit dem zehnjährigen Zins, darum nicht doppelt gezählt.'),
    p('10Y–2Y Yield Curve', '10 Jahre minus 3 Monate: reicht weiter zurück und half in beiden Hälften der Zeit.'),
    m('Treasury Term Premium', 'Schätzung der US-Notenbank, Veränderung in einem Jahr.'),
    m('Treasury Auction Bid-to-Cover', 'Auktionen zehnjähriger Anleihen laut US-Finanzministerium.'),
    a('Staatsanleihen-CDS'),
    p('Haushaltsdefizite', 'US Debt / GDP. Das Defizit selbst half zurückgerechnet nicht.'),
    a('Refinanzierungsbedarf von Staaten', 'Die KI prüft es bei „Staatsschulden“.'),
    m('Europäische Staatsanleihen', 'BTP–Bund Spread: Italien gegen Deutschland.'),
  ] },
  { id: 'economy', name: 'Wirtschaft', items: [
    m('Arbeitslosenquote USA', 'Sahm Rule: Anstieg über das Tief der letzten zwölf Monate.'),
    o('Arbeitslosenquote Europa', 'Die freie Reihe endet 2023. Gemessen werden US-Aktien, darum zählt vor allem die US-Wirtschaft.'),
    p('ISM Manufacturing PMI und Einkaufsmanagerindex', 'Philly Fed Survey seit 1968. Den ISM selbst sieht die KI nach.'),
    m('Industrieproduktion', 'Veränderung in einem Jahr.'),
    m('Konsumentenvertrauen', 'Umfrage der Universität Michigan.'),
    a('Unternehmensinsolvenzen'),
    m('Inflation', 'Verbraucherpreise der USA.'),
    p('Inflationserwartungen', 'Über Inflation und Term Premium. Die Umfrage der Universität Michigan half zurückgerechnet nicht in beiden Hälften der Zeit.'),
    p('Zinsentwicklung der Zentralbanken', 'Über die Yield Curve. Entscheide und Ausblick prüft die KI bei „Zinsen und Notenbanken“.'),
    m('Umkehr und Normalisierung der Yield Curve', 'Das Zeichen bleibt nach einer Umkehr zwölf Monate bestehen, erfasst also auch die Rückkehr.'),
  ] },
  { id: 'private', name: 'Private Credit und Shadow Banking', items: [
    a('Private Credit Default Rates'), a('Covenant-Lite-Anteil'), a('Loan-to-Value-Ratios', 'Die KI prüft es bei „Private Kredite“, sofern etwas veröffentlicht ist.'), a('Fund Redemption Requests'),
    a('Anteil illiquider Anlagen', 'Die KI prüft es bei „Private Kredite“, sofern etwas veröffentlicht ist.'), a('Leverage von Private-Credit-Fonds', 'Die KI prüft es bei „Private Kredite“.'), a('Payment-in-Kind-Zinsen'),
    a('Refinanzierung hoch verschuldeter Unternehmen', 'Die KI prüft es bei „Private Kredite“.'), a('Verbindungen zu Banken', 'Die KI prüft es bei „Private Kredite“ und „Banken und Immobilien“.'),
  ] },
  { id: 'world', name: 'Geopolitik und externe Risiken', items: [
    m('Geopolitical Risk Index', 'Teil „Drohungen“ von Caldara und Iacoviello.'),
    p('Brent Crude Oil', 'US-Öl WTI, weil die Reihe weiter zurückreicht. Beide laufen fast gleich.'),
    a('Erdgaspreise', 'Der Preis steht bei den Rohstoffen. Für Aktien prüft ihn die KI bei „Energie und Seewege“.'),
    a('Baltic Dry Index und Frachtkosten'),
    m('Handelskonflikte und Politik', 'Economic Policy Uncertainty. Laufende Zölle und Sanktionen prüft die KI.'),
    a('Militärische Eskalationen', 'Die KI prüft es bei „Krieg“ und „Taiwan und Ostasien“.'),
    a('Lieferketten', 'Die KI prüft es bei „Lieferketten“.'),
    a('Energieversorgung', 'Die KI prüft es bei „Energie und Seewege“.'),
    a('Handelsbeschränkungen', 'Die KI prüft es bei „Handelskrieg“.'),
  ] },
  { id: 'cyber', name: 'Cyberrisiken und Finanzinfrastruktur', items: [
    a('Cyberangriffe auf Banken', 'Die KI prüft es bei „Cyberangriff und Ausfall von Banken oder Börsen“.'), a('Ausfälle beim Bezahlen', 'Wie oben, samt internationalem Zahlungsverkehr.'), a('Störungen von Handelsplattformen', 'Wie oben.'),
    a('Ausfälle von Verwahrstellen', 'Wie oben.'), a('Sicherheitsvorfälle bei Finanzdienstleistern', 'Wie oben.'),
  ] },
  { id: 'investors', name: 'Positionierung und Anlegerverhalten', items: [
    m('CFTC Commitment of Traders', 'COT Index für den S&P 500 seit 1997.'),
    a('Hedgefonds-Nettoexposure'),
    a('Optionsmarkt und Put/Call Ratio'),
    a('Leveraged ETF Exposure', 'Die KI sieht es bei „Fondszuflüsse“ nach.'),
    m('Margin Debt', 'Zählt bei „Verhalten der Anleger“.'),
    a('Short Interest'),
    m('Extreme Anlegerpositionierungen', 'COT Index ab 90 und 3-Year Return.'),
    a('Zu- und Abflüsse bei Fonds'),
  ] },
  { id: 'history', name: 'Historische Vergleiche', items: [
    m('2000, 2008 und 2020', 'Ansicht „Krisen“: alle Bereiche 24, 12, 6 und 0 Monate vorher.'),
    m('Kreditwachstum, Hauspreise, Spreads und Volatilität vor Krisen', 'Ansicht „Krisen“, „Alle Messwerte einzeln zeigen“.'),
    p('Banken-CDS vor Krisen', 'Bank Stress (Euro). CDS selbst haben keine freie Vergangenheit.'),
  ] },
  { id: 'combos', name: 'Kombinationen', items: [
    m('Elf Verbindungen von Warnzeichen', 'Ansicht „Kombinationen“, jede mit Stand heute und Bilanz.'),
    p('Private Credit und Bankenstress', 'Ausfälle bei Firmenkrediten statt privater Kredite.'),
    p('KI-Bewertungen und enttäuschende Gewinne', 'Bewertung und Gewinne aller US-Aktien statt nur der Technologie.'),
  ] },
  { id: 'sources', name: 'Datenquellen', items: [
    m('FRED, CFTC und EZB', 'Direkt von der Quelle, dazu US-Notenbank und US-Finanzministerium.'),
    p('BIZ', 'Schulden und Hauspreise der BIZ kommen über FRED, der eigene Dienst war nicht erreichbar.'),
    p('CBOE', 'Der VIX kommt über FRED. Put/Call sieht die KI nach.'),
    a('IWF und ESRB', 'Die KI bevorzugt ihre Berichte als Quelle. Als Reihe liefern sie nichts, was hier fehlt.'),
  ] },
  { id: 'goal', name: 'Ziel des Systems', items: [
    m('20 bis 30 Messwerte regelmäßig prüfen', 'Es sind mehr als 30. Neue Werte holt die App täglich, sobald sie erscheinen.'),
    m('Ungewöhnliche Veränderungen erkennen', 'Im Überblick: was in drei Monaten neu auffällig oder wieder ruhig wurde.'),
    m('Score von 0 bis 100 mit drei Stufen', 'Normal unter 25, erhöht ab 25, kritisch ab 40.'),
    m('Rückrechnung, Fehlalarme und übersehene Krisen', 'Steht beim Score, beim Tacho und in der Ansicht „Krisen“.'),
    m('Stressszenarien für unbekannte Schocks', 'Ansicht „Stresstest“.'),
  ] },
];
