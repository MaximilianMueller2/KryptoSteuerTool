export interface Equivalent {
  id: string;
  name: string;
  /** Gerundeter Preis in Euro. */
  eur: number;
  /** Was der Preis bedeutet, ohne Punkt am Ende. */
  basis: string;
  source: { name: string; url: string };
  /** Stand der Quelle, „JJJJ“ oder „JJJJ-MM“. */
  asOf: string;
}

/**
 * Bekannte Preise in Deutschland für den Größenvergleich unter „Vermögen“, nach Preis geordnet. Bewusst Dinge, die jeder einordnen kann, und keine Luxusgüter.
 * Jeder Preis stammt aus der genannten Quelle, keiner ist geschätzt; einmal im Jahr prüfen.
 */
export const EQUIVALENTS: readonly Equivalent[] = [
  { id: 'smartphone', name: 'Smartphone der Spitzenklasse', eur: 1_300, asOf: '2026-12', basis: 'Preisempfehlung eines iPhone 17 Pro mit dem kleinsten Speicher', source: { name: 'inside digital', url: 'https://www.inside-digital.de/handys/apple-iphone-17-pro' } },
  { id: 'ebike', name: 'E-Bike', eur: 2_550, asOf: '2025', basis: 'Durchschnitt aller verkauften E-Bikes laut Zweirad-Industrie-Verband', source: { name: 'pedelec-elektro-fahrrad.de', url: 'https://pedelec-elektro-fahrrad.de/news/marktdaten-2025-fahrradbranche-bleibt-stabil-e-bikes-und-dienstradleasing-treiben-wachstum/660913/' } },
  { id: 'roller', name: 'Motorroller', eur: 5_350, asOf: '2026', basis: 'Grundpreis einer Vespa Primavera 125', source: { name: 'Motorrad', url: 'https://www.motorradonline.de/roller/vespa-modellpflege-2026-primavera-und-sprint-s-modernisiert/' } },
  { id: 'gebrauchtwagen', name: 'Gebrauchtwagen', eur: 18_310, asOf: '2025', basis: 'Durchschnittspreis laut DAT-Report 2026', source: { name: 'DAT', url: 'https://www.dat.de/fileadmin/de/images/produkte/DAT_Report/DAT_Report_NEW/2026/DAT-Report-2026-Kurzbericht.pdf' } },
  { id: 'neuwagen', name: 'Neuwagen', eur: 44_560, asOf: '2025', basis: 'Durchschnittspreis bei privaten Käufern laut DAT-Report 2026', source: { name: 'DAT', url: 'https://www.dat.de/fileadmin/de/images/produkte/DAT_Report/DAT_Report_NEW/2026/DAT-Report-2026-Kurzbericht.pdf' } },
  { id: 'gold', name: '1 kg Gold', eur: 108_000, asOf: '2026-12', basis: 'günstigste Angebote für einen Barren; der Preis ändert sich täglich', source: { name: 'gold.de', url: 'https://www.gold.de/kaufen/goldbarren/1kg/' } },
  { id: 'wohnung', name: 'Eigentumswohnung', eur: 279_000, asOf: '2026-11', basis: 'durchschnittlicher Kaufpreis laut Hauspreisindex von Europace', source: { name: 'Schwäbisch Hall', url: 'https://www.schwaebisch-hall.de/ratgeber/immobilie-kaufen/immobilienpreise.html' } },
  { id: 'haus', name: 'Haus aus dem Bestand', eur: 370_000, asOf: '2026-11', basis: 'durchschnittlicher Kaufpreis eines gebrauchten Ein- oder Zweifamilienhauses laut Hauspreisindex von Europace', source: { name: 'Schwäbisch Hall', url: 'https://www.schwaebisch-hall.de/ratgeber/immobilie-kaufen/immobilienpreise.html' } },
  { id: 'bus', name: 'Elektrischer Linienbus', eur: 580_000, asOf: '2025', basis: 'durchschnittliche Anschaffung eines Busses mit 12 Metern, ohne Ladestation', source: { name: 'Zeitung für kommunale Wirtschaft', url: 'https://www.zfk.de/mobilitaet/oepnv/der-elektrobus-markt-waechst-doch-die-kosten-tun-weh' } },
  { id: 'drehleiter', name: 'Drehleiter der Feuerwehr', eur: 880_000, asOf: '2026-04', basis: 'Kosten der neuen Drehleiter der Stadt Peine samt Nebenkosten', source: { name: 'Stadt Peine', url: 'https://www.peine.de/de-wAssets/docs/mediadaten_stadt/eigene_daten/Buero-des-Rates/presseinfo-archiv/2026/50-2026-Neue-Drehleiter-fuer-die-Freiwillige-Feuerwehr-Peine.pdf' } },
  { id: 'stadtbahn', name: 'Stadtbahn', eur: 5_000_000, asOf: '2025', basis: 'Stückpreis neuer Bahnen in Stuttgart, laut Bericht mehr als 5 Mio. €', source: { name: 'Stuttgarter Zeitung', url: 'https://www.stuttgarter-zeitung.de/lokales/stuttgart/nahverkehr-in-stuttgart-mehr-angebot-weitere-strecken-30-neue-stadtbahnen-fuer-die-ssb-78957928.html' } },
];
