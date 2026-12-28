/** Wohnort: Deutschland, Österreich, Schweiz oder ein anderes Land der EU bzw. des Europäischen Wirtschaftsraums. */
export type Home = 'DE' | 'AT' | 'CH' | 'EEA';
export type Purpose = 'crypto' | 'stocks' | 'both';

/** Gebühr für einen Auftrag in der Währung des Wohnorts. */
export interface Fee {
  percent?: number;
  fixed?: number;
  min?: number;
  /** Höchstens so viel Prozent des Auftrags; begrenzt die Mindestgebühr. */
  capPercent?: number;
  /** Zuschlag für Aufträge unter diesem Betrag. */
  small?: { below: number; extra: number };
  /** Feste Beträge je Größe; die letzte Stufe gilt auch darüber. */
  steps?: { upTo: number; fee: number }[];
}

/** Angebot für Krypto oder Wertpapiere. `how`: was die Gebühr meint; `spread`: dazu kommt ein Kursaufschlag, dessen Höhe der Anbieter nicht nennt. */
export interface Offer { homes: Home[]; fee: Fee; /** Abweichende Gebühr am Wohnort. */ local?: Partial<Record<Home, Fee>>; how: string; spread?: boolean }

export interface Source { title: string; url: string }

/** Börse oder Broker mit dem, was belegt ist. `null` heißt überall: nicht belegt. */
export interface Venue {
  /** Name wie in `provider-list.ts`. */
  name: string;
  /** Betreiber der Technik; ein Reservekonto beim selben Betreiber nützt bei einem Ausfall nichts. */
  system: string;
  licence: string;
  crypto?: Offer & { /** Ob du Coins auf deine eigene Wallet auszahlen kannst. */ wallet: boolean | null };
  stocks?: Offer & { /** Ob der Anbieter die Steuer am Wohnort selbst abführt. */ tax?: Partial<Record<Home, boolean>> };
  /** `guarantee`: Euro bzw. Franken bis 100.000 gesetzlich gesichert. `separate`: Vermögen der Kunden getrennt verwahrt, ohne diese Garantie. */
  cash: 'guarantee' | 'separate' | null;
  safety: string;
  /** Erreichbarkeit: 1 = an einem Tag mit großem Ansturm gestört, 2 = nur kleinere Störungen belegt, `null` = nichts Verlässliches gefunden. Mehr als 2 gibt es nicht, weil niemand das neutral misst. */
  stress: { level: 1 | 2 | null; text: string };
  /** Was man vorher wissen sollte. */
  note?: string;
  sources: Source[];
}

/** Stand der Angaben. Einmal im Jahr alles prüfen, siehe docs/16-boersen-finder.md. */
export const AS_OF = '28.12.2026';

const EU: Home[] = ['DE', 'AT', 'EEA'];
const UNKNOWN = { level: null, text: 'Nichts Verlässliches gefunden. Das heißt nicht, dass es keine Ausfälle gab.' } as const;
const src = (title: string, url: string): Source => ({ title, url });

export const VENUES: Venue[] = [
  {
    name: 'Bitvavo', system: 'Bitvavo', licence: 'MiCA-Lizenz der niederländischen Aufsicht AFM',
    crypto: { homes: EU, fee: { percent: 0.25 }, how: 'Sofort ausgeführter Auftrag; wartende Aufträge 0,15 %.', wallet: true },
    cash: 'separate', safety: 'Coins liegen in einer eigenen Stiftung, Euro auf einem Treuhandkonto bei einer Bank.',
    stress: { level: 2, text: 'Beim Absturz am 10.10.2025 kamen Auszahlungen verspätet. Am 4.12.2026 ging mit Euro gut dreieinhalb Stunden nichts.' },
    sources: [
      src('Gebühren', 'https://bitvavo.com/en/fees'), src('MiCA-Lizenz', 'https://bitvavo.com/en/news/bitvavo-obtains-mica-licence'), src('Bedingungen', 'https://bitvavo.com/en/terms'),
      src('Störung 10.10.2025', 'https://status.bitvavo.com/incidents/01K785KAS3YF9KVJQ0R7RWF3H1'), src('Störung 4.12.2026', 'https://pingoru.io/providers/bitvavo/incidents/12520905'),
    ],
  },
  {
    name: 'Bybit', system: 'Bybit', licence: 'MiCA-Lizenz der österreichischen Aufsicht FMA (Bybit EU)',
    crypto: { homes: EU, fee: { percent: 0.25 }, how: 'Handel auf bybit.eu bis 100.000 USDC Umsatz.', wallet: true },
    cash: 'separate', safety: 'Laut Bedingungen liegen deine Coins getrennt vom Vermögen der Börse. Was mit Euro passiert, war nicht zu finden.',
    stress: UNKNOWN, note: 'Nur bybit.eu hat die Lizenz, nicht die weltweite Seite. Malta ist ausgenommen.',
    sources: [
      src('Lizenz bei der FMA', 'https://www.fma.gv.at/en/granting-of-authorisation-bybit-eu-gmbh/'), src('Gebühren', 'https://www.bybit.eu/en-EU/announcement-info/fee-rate/'),
      src('Auszahlung', 'https://www.bybit.eu/en-EU/learn/bybit-guide/how-to-withdraw-or-transfer-crypto-eu'), src('Bedingungen (Kopie)', 'https://www.scribd.com/document/899013864/Bybit-EU-Legal-Documents-En'),
    ],
  },
  {
    name: 'Bitpanda', system: 'Bitpanda', licence: 'MiCA-Lizenz der FMA (Österreich) und der BaFin',
    crypto: { homes: EU, fee: { percent: 0.25 }, how: 'Nur im Bereich „Fusion“. Der einfache Kauf kostet 0,99 bis 2,49 % Aufschlag.', wallet: true },
    stocks: { homes: ['DE', 'AT'], fee: { fixed: 1 }, how: 'Je Auftrag, kein Depotentgelt.', tax: { DE: true } },
    cash: 'separate', safety: 'Coins treuhänderisch getrennt. Keine Bank: Euro sind getrennt verwahrt, aber nicht durch die Einlagensicherung geschützt.',
    stress: { level: 2, text: 'Am 24.11.2026 ging der Aktienhandel gut eine Stunde nicht.' },
    note: 'Ob in Österreich die Steuer auf Aktien automatisch abgeht, ist widersprüchlich beschrieben.',
    sources: [
      src('Kosten Krypto', 'https://cdn.bitpanda.com/terms-and-conditions/cost-transparency-crypto-bitpanda-de-latest.pdf'), src('Kosten Aktien', 'https://cdn.bitpanda.com/terms-and-conditions/cost-transparency-equity-bitpanda-de-1.0.0.pdf'),
      src('Verwahrung', 'https://cdn.bitpanda.com/terms-and-conditions/summary-of-custody-policy-bitpanda-en-1.0.1.pdf'), src('Auszahlung', 'https://support.bitpanda.com/hc/en-us/articles/360000902845-Withdraw-cryptocurrencies'),
      src('Steuer in Deutschland', 'https://www.handelsblatt.com/vergleich/anbieter/bitpanda-online-broker/'), src('Störungen', 'https://incidenthub.cloud/status/bitpanda'),
    ],
  },
  {
    name: 'OKX', system: 'OKX', licence: 'MiCA-Lizenz der maltesischen Aufsicht MFSA',
    crypto: { homes: EU, fee: { percent: 0.35 }, how: 'Sofort ausgeführter Auftrag; wartende Aufträge 0,20 %.', wallet: true },
    cash: 'separate', safety: 'Coins sind rechtlich vom Vermögen der Börse getrennt, Euro liegen auf getrennten Kundenkonten bei Banken.',
    stress: { level: null, text: 'Widersprüchlich: OKX sagt, am 10.10.2025 lief alles; eine andere Quelle nennt zeitweise Ausfälle.' },
    sources: [
      src('Gebühren', 'https://www.okx.com/en-eu/help/what-are-the-new-trading-fees-for-eea-users'), src('Verwahrung', 'https://www.okx.com/en-eu/help/custody-policy-eea'), src('Auszahlung', 'https://www.okx.com/en-eu/fees/withdrawal-info'),
      src('Eigene Aussage zum 10.10.2025', 'https://www.okx.com/en-us/learn/bitcoin-cex-liquidation-crash'),
    ],
  },
  {
    name: 'Coinbase', system: 'Coinbase', licence: 'MiCA-Lizenz der luxemburgischen Aufsicht CSSF',
    crypto: { homes: EU, fee: { percent: 0.5 }, how: 'Nur in der Ansicht „Advanced“; wartende Aufträge 0,25 %. Der einfache Kauf ist teurer.', wallet: true },
    cash: 'separate', safety: 'Coins werden 1:1 gehalten und gehören laut Coinbase den Kunden.',
    stress: { level: 1, text: 'Beim Absturz am 10.10.2025 war Coinbase langsam und gestört, viele konnten nicht handeln.' },
    sources: [
      src('MiCA-Lizenz', 'https://help.coinbase.com/en/coinbase/other-topics/other/mica-cblu'), src('Gebühren', 'https://www.coinbase.com/blog/were-lowering-fees-for-many-active-traders-on-coinbase-advanced'),
      src('Verwahrung', 'https://www.coinbase.com/blog/how-coinbase-protects-customer-assets'), src('Auszahlung', 'https://help.coinbase.com/en/coinbase/getting-started/getting-started-with-coinbase/send-and-receive'), src('Störung 10.10.2025', 'https://ambcrypto.com/outages-hit-binance-coinbase-and-robinhood-as-9-5-billion-liquidations-hit-the-market/'),
    ],
  },
  {
    name: 'Kraken', system: 'Kraken', licence: 'MiCA-Lizenz der irischen Zentralbank',
    crypto: { homes: EU, fee: { percent: 0.8 }, how: 'Sofort ausgeführter Auftrag in „Pro“; wartende Aufträge 0,40 %. In der App 1 % plus Kursaufschlag.', wallet: true },
    stocks: { homes: EU, fee: { fixed: 0 }, how: 'Nur Aktien und ETFs aus den USA, keine europäischen ETFs.', tax: { DE: false } },
    cash: 'separate', safety: 'Coins liegen getrennt und treuhänderisch; Kraken lässt seine Reserven regelmäßig nachweisen.',
    stress: { level: 1, text: 'Beim Absturz am 10.10.2025 war Kraken rund zwei Stunden schwer erreichbar.' },
    sources: [
      src('MiCA-Lizenz', 'https://blog.kraken.com/news/mica-license-central-bank-of-ireland'), src('Gebühren', 'https://www.kraken.com/pro/fees'), src('Bedingungen', 'https://www.kraken.com/legal/eea-terms'),
      src('US-Aktien', 'https://blog.kraken.com/product/equities/announcing-us-listed-stock-trading-for-eea-customers'), src('Auszahlung', 'https://support.kraken.com/articles/360030303832-overview-of-fees-on-kraken'),
      src('Störung 10.10.2025', 'https://tabchart.com/crypto-exchange-outages'),
    ],
  },
  {
    name: 'BISON', system: 'Börse Stuttgart', licence: 'Verwahrung mit Lizenz bei der Boerse Stuttgart Digital Custody (Deutschland)',
    crypto: { homes: ['DE', 'AT'], fee: { percent: 1.25 }, how: 'Keine Gebühr, sondern im Schnitt 1,25 % Kursaufschlag bei Bitcoin und Ethereum, 1,75 % bei anderen Coins.', wallet: true },
    cash: 'separate', safety: 'Coins liegen treuhänderisch bei der Tochter der Börse Stuttgart. Wie Euro geschützt sind, war nicht zu finden.',
    stress: UNKNOWN,
    sources: [src('Gebühren', 'https://bisonapp.com/gebuehren/'), src('Verwahrung', 'https://support.bisonapp.com/hc/de/articles/4402641184657-Wie-werden-meine-Kryptow%C3%A4hrungen-verwahrt'), src('Bedingungen der Verwahrung', 'https://bisonapp.com/wp-content/uploads/2024/01/BISON_BSDC_AGB.pdf')],
  },
  {
    name: 'Trade Republic', system: 'Trade Republic', licence: 'Deutsche Bank unter Aufsicht der BaFin, Krypto nach MiCA zugelassen',
    crypto: { homes: ['DE', 'AT'], fee: { fixed: 1 }, spread: true, how: 'Je Auftrag.', wallet: true },
    stocks: { homes: ['DE', 'AT'], fee: { fixed: 1 }, how: 'Je Auftrag; Sparpläne kostenlos.', tax: { DE: true, AT: true } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert. Coins und Wertpapiere gehören dir und fallen nicht in die Insolvenzmasse.',
    stress: { level: 1, text: 'Im Börsensturz am 7.4.2025 gestört, am 18.3.2026 morgens kurz nicht erreichbar.' },
    sources: [
      src('Gebühren Krypto', 'https://support.traderepublic.com/de-de/436-Welche-Gebühren-fallen-beim-Handel-mit-Crypto-an'), src('Krypto', 'https://traderepublic.com/de-de/crypto'), src('Kundenvereinbarung', 'https://assets.traderepublic.com/assets/files/CA_DE-de.pdf'),
      src('Störung 7.4.2025', 'https://www.finanztip.de/daily/boersen-absturz-trade-republic-mit-problemen/'),
      src('Störung 18.3.2026', 'https://www.wiwo.de/technologie/digitale-welt/trade-republic-stoerung-neobroker-am-mittwochmorgen-kurzzeitig-nicht-erreichbar/100209489.html'), src('Steuer in Österreich', 'https://www.capitalo.at/depot/steuereinfach'),
    ],
  },
  {
    name: 'Scalable Capital', system: 'Scalable Capital', licence: 'Deutsche Bank unter Aufsicht der BaFin',
    stocks: { homes: ['DE', 'AT'], fee: { fixed: 0.99 }, how: 'Je Auftrag ohne Abo; mit Abo (4,99 € im Monat) ab 250 € kostenlos. Sparpläne kostenlos.', tax: { DE: true } },
    cash: 'guarantee', safety: 'Euro sind je Bank bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir.',
    stress: { level: 1, text: 'Am 7.4.2025 gab es Probleme bei Anmeldung und Anzeige; Aufträge liefen laut Anbieter weiter.' },
    note: 'Krypto gibt es nur als Wertpapier, nicht als echte Coins. In Österreich soll die Steuer seit 8.10.2026 automatisch abgehen; die Quellen widersprechen sich.',
    sources: [src('Gebühren', 'https://de.scalable.capital/en/trading-costs'), src('Krypto', 'https://www.wiwo.de/vergleich/scalable-capital-bitcoin-kaufen/'), src('Störung 7.4.2025', 'https://www.stuttgarter-nachrichten.de/wissen/scalable-app-stoerung-mhsd-79213838.html')],
  },
  {
    name: 'Finanzen invest', system: 'Baader Bank', licence: 'Deutscher Broker, Depot bei der Baader Bank',
    crypto: { homes: ['DE'], fee: { percent: 1 }, spread: true, how: 'Je Auftrag.', wallet: false },
    stocks: { homes: ['DE'], fee: { fixed: 0, small: { below: 500, extra: 1 } }, how: 'Ab 500 € kostenlos, darunter 1 €.', tax: { DE: true } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir. Coins verwahrt Tangany, ohne Einlagensicherung.',
    stress: UNKNOWN, note: 'Hieß früher finanzen.net zero.',
    sources: [src('Preisverzeichnis', 'https://mein.finanzen-zero.net/api/documents/20261101/ZERO_PLV_WERTPAPIERE'), src('Fakten zum Angebot', 'https://www.finanzen.net/ratgeber/allgemein/fakten-zu-finanzen-invest/')],
  },
  {
    name: 'Traders Place', system: 'Baader Bank', licence: 'Deutscher Broker, Depot bei der Baader Bank',
    crypto: { homes: ['DE'], fee: { percent: 0.9 }, spread: true, how: 'Die Quellen nennen 0,9 bis etwa 1 %.', wallet: null },
    stocks: { homes: ['DE'], fee: { fixed: 0, small: { below: 500, extra: 0.95 } }, how: 'Ab 500 € kostenlos, darunter 0,95 €.', tax: { DE: true } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir. Coins verwahrt Tangany, ohne Einlagensicherung.',
    stress: UNKNOWN,
    sources: [src('Test des Angebots', 'https://extraetf.com/krypto-broker/traders-place-krypto-broker-im-test')],
  },
  {
    name: 'ING', system: 'ING', licence: 'Deutsche Bank unter Aufsicht der BaFin',
    stocks: { homes: ['DE'], fee: { fixed: 4.9, percent: 0.25 }, how: 'Höchstens 69,90 €, dazu je nach Handelsplatz bis 14,90 €. ETF-Sparpläne kostenlos.', tax: { DE: true } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir und lassen sich auf eine andere Bank übertragen.',
    stress: UNKNOWN, note: 'Krypto gibt es nur als Wertpapier, nicht als echte Coins.',
    sources: [src('Preise', 'https://www.ing.de/sparen-anlegen/direkt-depot/konditionen/'), src('Einlagensicherung', 'https://www.ing.de/wissen/einlagensicherung/')],
  },
  {
    name: 'Interactive Brokers', system: 'Interactive Brokers', licence: 'Broker unter Aufsicht der irischen Zentralbank; Krypto über zerohash',
    crypto: { homes: EU, fee: { percent: 0.18, min: 1.75, capPercent: 1 }, how: 'Elf Coins, ohne Kursaufschlag. Mindestens 1,75 US-Dollar, höchstens 1 %.', wallet: null },
    stocks: { homes: ['DE', 'AT', 'CH', 'EEA'], fee: { percent: 0.05, min: 1.25 }, local: { CH: { percent: 0.05, min: 1.5 } }, how: 'Kein Depotentgelt.', tax: { DE: false } },
    cash: 'separate', safety: 'Vermögen der Kunden ist getrennt. Statt der Einlagensicherung greift eine irische Entschädigung: 90 %, höchstens 20.000 €. Coins liegen bei zerohash.',
    stress: UNKNOWN, note: 'Umfangreich, eher für Geübte.',
    sources: [
      src('Gebühren Aktien', 'https://www.interactivebrokers.ie/de/pricing/commissions-stocks.php'), src('Gebühren Krypto', 'https://www.interactivebrokers.ie/en/pricing/commissions-crypto-assets.php'),
      src('Schutz der Kunden', 'https://www.interactivebrokers.com/support/faq/content/ibkr-ireland-account-protected-126537062'),
    ],
  },
  {
    name: 'flatex', system: 'flatex', licence: 'Deutsche Bank unter Aufsicht der BaFin, in Österreich aktiv',
    stocks: { homes: ['AT'], fee: { fixed: 5.9 }, how: 'Bis 3.500 €, dazu Gebühren der Börse. Sparplan 1,50 €.', tax: { AT: true } },
    cash: 'guarantee', safety: 'Bank mit gesetzlicher Einlagensicherung bis 100.000 €, Wertpapiere gehören dir.',
    stress: UNKNOWN, note: 'Gemeint ist das Angebot für Österreich.',
    sources: [src('Vergleich der Gebühren', 'https://finanzinfo.at/trading/online-broker/'), src('Test', 'https://www.capitalo.at/anbieter/flatex/produkte/depot'), src('Steuer in Österreich', 'https://www.capitalo.at/depot/steuereinfach')],
  },
  {
    name: 'DADAT', system: 'DADAT', licence: 'Österreichische Bank',
    stocks: { homes: ['AT'], fee: { fixed: 3.9, percent: 0.1 }, how: 'Handel an der Börse Wien.', tax: { AT: true } },
    cash: 'guarantee', safety: 'Bank mit gesetzlicher Einlagensicherung bis 100.000 €, Wertpapiere gehören dir.',
    stress: UNKNOWN, note: 'Krypto gibt es seit Dezember 2025 über eine eigene Tochter; deren Gebühr war nicht zu finden.',
    sources: [src('Vergleich der Gebühren', 'https://finanzinfo.at/trading/online-broker/'), src('Steuer und Angebot', 'https://www.capitalo.at/anbieter/dadat')],
  },
  {
    name: 'Yuh', system: 'Swissquote', licence: 'App der Schweizer Bank Swissquote unter Aufsicht der FINMA',
    crypto: { homes: ['CH'], fee: { percent: 1 }, how: 'Je Auftrag.', wallet: false },
    stocks: { homes: ['CH'], fee: { percent: 0.5, min: 1 }, how: 'Kein Depotentgelt; Währungswechsel 0,95 %.' },
    cash: 'guarantee', safety: 'Franken sind bis 100.000 CHF gesichert, zusammen mit einem Konto bei Swissquote. Wertpapiere gehören dir.',
    stress: UNKNOWN,
    sources: [src('Vergleich mit Swissquote', 'https://thepoorswiss.com/de/yuh-vs-swissquote/'), src('Broker-Vergleich Schweiz', 'https://www.sparkojote.ch/broker-vergleich-schweiz/'), src('Auszahlung von Krypto', 'https://www.becomewealthy.ch/en/post/swissquote-crypto')],
  },
  {
    name: 'Swissquote', system: 'Swissquote', licence: 'Schweizer Bank unter Aufsicht der FINMA',
    crypto: { homes: ['CH'], fee: { percent: 1 }, how: 'Bei großem Umsatz weniger; Auszahlung auf die eigene Wallet etwa 10 US-Dollar.', wallet: true },
    stocks: { homes: ['CH'], fee: { steps: [{ upTo: 500, fee: 3 }, { upTo: 1000, fee: 5 }, { upTo: Infinity, fee: 9 }] }, how: 'Gilt für „ETF Leaders“ an der SIX; Aktien und andere ETFs sind teurer. Dazu Depotgebühr, je nach Quelle 60 bis 200 CHF im Jahr.' },
    cash: 'guarantee', safety: 'Franken sind bis 100.000 CHF gesichert, zusammen mit einem Konto bei Yuh. Wertpapiere gehören dir.',
    stress: UNKNOWN,
    sources: [src('Gebühren ETF', 'https://www.swissquote.com/de-ch/private/trade/pricing/securities/etfs'), src('Gebühren im Überblick', 'https://liebefinanzen.ch/swissquote-gebuehren/'), src('Wallet', 'https://www.swissquote.com/en-ch/private/trade/products/cryptocurrencies/wallet')],
  },
  {
    name: 'Saxo', system: 'Saxo', licence: 'Schweizer Bank unter Aufsicht der FINMA',
    stocks: { homes: ['CH'], fee: { percent: 0.08, min: 3 }, how: 'Schweizer Börse, kein Depotentgelt.' },
    cash: 'guarantee', safety: 'Franken sind bis 100.000 CHF gesichert, Wertpapiere gehören dir.',
    stress: UNKNOWN,
    sources: [src('Broker-Vergleich Schweiz', 'https://www.sparkojote.ch/broker-vergleich-schweiz/'), src('Bester Broker Schweiz', 'https://liebefinanzen.ch/en/best-broker-switzerland/')],
  },
];

/** Bekannte Namen, die der Finder nicht vorschlägt, mit Grund. */
export const LEFT_OUT: { name: string; purposes: Purpose[]; reason: string; source: Source }[] = [
  { name: 'Binance', purposes: ['crypto', 'both'], reason: 'Hat keine MiCA-Lizenz und nimmt seit dem 1.7.2026 keine neuen Kunden aus der EU.', source: src('Coinpaprika', 'https://coinpaprika.com/news/binance-lost-eu-license-kept-users-esma/') },
  { name: 'Bitget', purposes: ['crypto', 'both'], reason: 'Hat die MiCA-Lizenz in Österreich erst seit dem 18.12.2026; die Freigabe für Deutschland stand noch aus.', source: src('CASP Tracker', 'https://casptracker.eu/exchange/bitget/') },
  { name: 'Bitstamp', purposes: ['crypto'], reason: 'Hat eine MiCA-Lizenz (Luxemburg), aber die Quellen nennen Gebühren zwischen 0,40 und 0,95 %.', source: src('Gebühren', 'https://www.bitstamp.net/fee-schedule/') },
];
