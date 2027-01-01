/** Wohnort: Deutschland, Österreich, Schweiz oder ein anderes Land der EU bzw. des Europäischen Wirtschaftsraums. */
export type Home = 'DE' | 'AT' | 'CH' | 'EEA';
export type Purpose = 'crypto' | 'stocks' | 'both';

/** Funktionen, die man brauchen kann: Hebel, Stop-Loss und Limit, regelmäßig kaufen, Staking, große Auswahl an Coins. */
export type Need = 'leverage' | 'orders' | 'plan' | 'staking' | 'coins';
/** Was ein Anbieter dabei kann: 3 = voll, 2 = eingeschränkt, 1 = belegt nicht (Coins: kleine Auswahl). Maßstab in docs/16-boersen-finder.md. */
export interface Feature { level: 1 | 2 | 3; text: string; /** Wohnorte, an denen es das nicht gibt. */ except?: Home[] }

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
export interface Offer { homes: Home[]; fee: Fee; /** Abweichende Gebühr am Wohnort. */ local?: Partial<Record<Home, Fee>>; how: string; spread?: boolean; /** Belegte Funktionen; was fehlt, ist nicht belegt. */ can?: Partial<Record<Need, Feature>> }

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
/** Kurzform: Stufe und Beschreibung einer Funktion. */
const f = (level: Feature['level'], text: string, except?: Home[]): Feature => ({ level, text, ...(except && { except }) });
const src = (title: string, url: string): Source => ({ title, url });

export const VENUES: Venue[] = [
  {
    name: 'Bitvavo', system: 'Bitvavo', licence: 'MiCA-Lizenz der niederländischen Aufsicht AFM',
    crypto: { homes: EU, fee: { percent: 0.25 }, how: 'Gilt für sofortige Käufe. Wer einen Wunschkurs setzt und wartet, zahlt 0,15 %.', wallet: true, can: {
        leverage: f(2, 'Kauf auf Kredit, laut Bitvavo bis 10-fach, an anderer Stelle bis 5-fach. Keine Futures.'),
        orders: f(3, 'Stop-Loss, Take-Profit und beides verknüpft (OCO).'),
        plan: f(3, 'Regelmäßige Käufe, auf Wunsch täglich.'),
        staking: f(3, 'Rund 25 Coins, ohne feste Bindung.'),
        coins: f(3, 'Über 400 Coins.'),
      } },
    cash: 'separate', safety: 'Coins liegen in einer eigenen Stiftung, Euro auf einem Treuhandkonto bei einer Bank.',
    stress: { level: 2, text: 'Beim Absturz am 10.10.2025 kamen Auszahlungen verspätet. Am 4.12.2026 ging mit Euro gut dreieinhalb Stunden nichts.' },
    sources: [
      src('Gebühren', 'https://bitvavo.com/en/fees'), src('Gebühren im Rechenbeispiel', 'https://cryptoticker.io/de/bitvavo-gebuehren-spread/'), src('MiCA-Lizenz', 'https://bitvavo.com/en/news/bitvavo-obtains-mica-licence'), src('Bedingungen', 'https://bitvavo.com/en/terms'),
      src('Störung 10.10.2025', 'https://status.bitvavo.com/incidents/01K785KAS3YF9KVJQ0R7RWF3H1'), src('Störung 4.12.2026', 'https://pingoru.io/providers/bitvavo/incidents/12520905'),
      src('Hebel', 'https://bitvavo.com/en/margin-trading'), src('Stop-Loss', 'https://support.bitvavo.com/hc/en-us/articles/4405191439633-What-is-a-Stop-Limit-and-Stop-market-order-and-how-do-I-place-one'), src('Sparplan im Vergleich', 'https://finanzwissen.de/vergleich/krypto-boersen/sparplan/'), src('Staking im Vergleich', 'https://www.handelsblatt.com/vergleich/krypto-staking-renditen/'), src('Zahl der Coins', 'https://defillama.com/exchange/bitvavo/information'),
    ],
  },
  {
    name: 'Bybit', system: 'Bybit', licence: 'MiCA-Lizenz der österreichischen Aufsicht FMA (Bybit EU)',
    crypto: { homes: EU, fee: { percent: 0.25 }, how: 'Gilt auf bybit.eu, bis du für 100.000 USDC gehandelt hast; danach wird es günstiger.', wallet: true, can: {
        leverage: f(2, 'Kauf auf Kredit bis 10-fach. Futures gibt es auf bybit.eu nicht, die Zulassung dafür steht aus.'),
        orders: f(3, 'Stop-Loss, Take-Profit und Trailing Stop.'),
        plan: f(3, 'Regelmäßige Käufe, nicht in Österreich.', ['AT']),
        coins: f(2, 'Rund 100 Coins.'),
      } },
    cash: 'separate', safety: 'Laut Bedingungen liegen deine Coins getrennt vom Vermögen der Börse. Was mit Euro passiert, war nicht zu finden.',
    stress: UNKNOWN, note: 'Nur bybit.eu hat die Lizenz, nicht die weltweite Seite. Malta ist ausgenommen.',
    sources: [
      src('Lizenz bei der FMA', 'https://www.fma.gv.at/en/granting-of-authorisation-bybit-eu-gmbh/'), src('Gebühren', 'https://www.bybit.eu/en-EU/announcement-info/fee-rate/'),
      src('Auszahlung', 'https://www.bybit.eu/en-EU/learn/bybit-guide/how-to-withdraw-or-transfer-crypto-eu'), src('Bedingungen (Kopie)', 'https://www.scribd.com/document/899013864/Bybit-EU-Legal-Documents-En'),
      src('Hebel', 'https://www.bybit.eu/en-EU/help-center/article/Introduction-to-Spot-Margin-Trading'), src('Stop-Loss', 'https://www.bybit.eu/en-EU/help-center/article/Trailing-Stop-Order-Spot-and-Spot-Margin-Trading'), src('Sparplan und Coins', 'https://forexrev.com/cryptocurrency-exchanges/bybit/'), src('Stand der Zulassung für Futures', 'https://casptracker.eu/exchange/bybit/'),
    ],
  },
  {
    name: 'Bitpanda', system: 'Bitpanda', licence: 'MiCA-Lizenz der FMA (Österreich) und der BaFin',
    crypto: { homes: EU, fee: { percent: 0.25 }, how: 'Nur im Bereich „Fusion“. Der einfache Kauf kostet 0,99 bis 2,49 % Aufschlag.', wallet: true, can: {
        leverage: f(2, 'Kauf auf Kredit bis 10-fach auf über 120 Coins. Keine Futures; das Halten kostet jeden Tag.'),
        orders: f(3, 'Limit und Stop-Limit im Bereich „Fusion“.'),
        plan: f(3, 'Sparplan auf über 600 Coins.'),
        staking: f(3, 'Rund 40 Coins.'),
        coins: f(3, 'Über 600 Coins.'),
      } },
    stocks: { homes: ['DE', 'AT'], fee: { fixed: 1 }, how: 'Das Depot selbst kostet nichts.', tax: { DE: true }, can: {
        leverage: f(2, 'Kauf auf Kredit bis 20-fach. Du kannst mehr verlieren als deinen Einsatz (Nachschusspflicht).'),
      } },
    cash: 'separate', safety: 'Coins treuhänderisch getrennt. Keine Bank: Euro sind getrennt verwahrt, aber nicht durch die Einlagensicherung geschützt.',
    stress: { level: 2, text: 'Am 24.11.2026 ging der Aktienhandel gut eine Stunde nicht.' },
    note: 'Ob in Österreich die Steuer auf Aktien automatisch abgeht, ist widersprüchlich beschrieben.',
    sources: [
      src('Kosten Krypto', 'https://cdn.bitpanda.com/terms-and-conditions/cost-transparency-crypto-bitpanda-de-latest.pdf'), src('Kosten Aktien', 'https://cdn.bitpanda.com/terms-and-conditions/cost-transparency-equity-bitpanda-de-1.0.0.pdf'),
      src('Verwahrung', 'https://cdn.bitpanda.com/terms-and-conditions/summary-of-custody-policy-bitpanda-en-1.0.1.pdf'), src('Auszahlung', 'https://support.bitpanda.com/hc/en-us/articles/360000902845-Withdraw-cryptocurrencies'),
      src('Steuer in Deutschland', 'https://www.handelsblatt.com/vergleich/anbieter/bitpanda-online-broker/'), src('Störungen', 'https://incidenthub.cloud/status/bitpanda'),
      src('Hebel Krypto', 'https://bitcoin-2go.de/bitpanda-leverage-hebel-trading/'), src('Hebel Aktien', 'https://www.broker-test.at/news/bitpanda-margin-trading-20x-hebel-auf-aktien-nachschusspflicht-inklusive/'), src('Stop-Limit', 'https://cdn.bitpanda.com/terms-and-conditions/advanced-trading-bitpanda-bitpanda-gmbh-en-1.0.0.pdf'), src('Coins und Sparplan', 'https://rankia.de/krypto-broker-vergleich/'), src('Staking im Vergleich', 'https://www.handelsblatt.com/vergleich/krypto-staking-renditen/'),
    ],
  },
  {
    name: 'OKX', system: 'OKX', licence: 'MiCA-Lizenz der maltesischen Aufsicht MFSA',
    crypto: { homes: EU, fee: { percent: 0.35 }, how: 'Gilt für sofortige Käufe. Wer einen Wunschkurs setzt und wartet, zahlt 0,20 %.', wallet: true, can: {
        leverage: f(3, 'Futures („X-Perps“) bis 10-fach, in der EU zugelassen; vorher prüft OKX dein Wissen.'),
        orders: f(3, 'Stop-Loss, Take-Profit und Trailing Stop.'),
        plan: f(3, 'Regelmäßige Käufe, täglich bis monatlich.'),
        coins: f(2, 'Rund 270 Coins.'),
      } },
    cash: 'separate', safety: 'Coins sind rechtlich vom Vermögen der Börse getrennt, Euro liegen auf getrennten Kundenkonten bei Banken.',
    stress: { level: null, text: 'Widersprüchlich: OKX sagt, am 10.10.2025 lief alles; eine andere Quelle nennt zeitweise Ausfälle.' },
    sources: [
      src('Gebühren', 'https://www.okx.com/en-eu/help/what-are-the-new-trading-fees-for-eea-users'), src('Verwahrung', 'https://www.okx.com/en-eu/help/custody-policy-eea'), src('Auszahlung', 'https://www.okx.com/en-eu/fees/withdrawal-info'),
      src('Eigene Aussage zum 10.10.2025', 'https://www.okx.com/en-us/learn/bitcoin-cex-liquidation-crash'),
      src('Futures', 'https://www.okx.com/en-eu/learn/okx-x-perps-mifid-regulated-crypto-futures-derivatives-europe'), src('Stop-Loss', 'https://www.okx.com/en-eu/help/how-to-transfer-crypto-from-bybit-to-okx'), src('Sparplan', 'https://www.okx.com/en-eu/help/how-do-i-set-up-a-recurring-buy-plan'), src('Zahl der Coins', 'https://brokersandexchanges.com/best/staking/'),
    ],
  },
  {
    name: 'Coinbase', system: 'Coinbase', licence: 'MiCA-Lizenz der luxemburgischen Aufsicht CSSF',
    crypto: { homes: EU, fee: { percent: 0.5 }, how: 'Nur in der Ansicht „Advanced“, der einfache Kauf ist teurer. Wer dort einen Wunschkurs setzt und wartet, zahlt 0,25 %.', wallet: true, can: {
        leverage: f(3, 'Futures bis 10-fach auf Bitcoin und Ethereum, auf andere etwa 4- bis 5-fach; in der EU zugelassen.'),
        orders: f(3, 'Stop-Limit und verknüpfte Orders (Bracket) in „Advanced“.'),
        plan: f(3, 'Regelmäßige Käufe.'),
        staking: f(2, 'Wenige Coins; Coinbase behält einen großen Teil des Ertrags.'),
        coins: f(2, 'Rund 260 bis 310 Coins.'),
      } },
    cash: 'separate', safety: 'Coins werden 1:1 gehalten und gehören laut Coinbase den Kunden.',
    stress: { level: 1, text: 'Beim Absturz am 10.10.2025 war Coinbase langsam und gestört, viele konnten nicht handeln.' },
    sources: [
      src('MiCA-Lizenz', 'https://help.coinbase.com/en/coinbase/other-topics/other/mica-cblu'), src('Gebühren', 'https://www.coinbase.com/blog/were-lowering-fees-for-many-active-traders-on-coinbase-advanced'),
      src('Verwahrung', 'https://www.coinbase.com/blog/how-coinbase-protects-customer-assets'), src('Auszahlung', 'https://help.coinbase.com/en/coinbase/getting-started/getting-started-with-coinbase/send-and-receive'), src('Störung 10.10.2025', 'https://ambcrypto.com/outages-hit-binance-coinbase-and-robinhood-as-9-5-billion-liquidations-hit-the-market/'),
      src('Futures', 'https://decrypt.co/360420/coinbase-debuts-crypto-futures-european-traders-bitcoin-ethereum'), src('Orderarten', 'https://help.coinbase.com/en/coinbase/trading-and-funding/advanced-trade/order-types'), src('Sparplan', 'https://help.coinbase.com/en/coinbase/trading-and-funding/buying-selling-or-converting-crypto/how-can-i-create-or-cancel-a-recurring-transaction'), src('Staking im Vergleich', 'https://www.handelsblatt.com/vergleich/krypto-staking-renditen/'), src('Zahl der Coins', 'https://www.handelsblatt.com/vergleich/krypto-boersen-vergleich/'),
    ],
  },
  {
    name: 'Kraken', system: 'Kraken', licence: 'MiCA-Lizenz der irischen Zentralbank',
    crypto: { homes: EU, fee: { percent: 0.8 }, how: 'Gilt für sofortige Käufe in „Pro“. Wer dort einen Wunschkurs setzt und wartet, zahlt 0,40 %. Der einfache Kauf in der App kostet 1 % plus Kursaufschlag.', wallet: true, can: {
        leverage: f(3, 'Futures bis 10-fach, in der EU zugelassen. Gebühr laut Vergleichsseite 0,02 bis 0,05 % je Auftrag.'),
        orders: f(3, 'Stop-Loss, Take-Profit und Trailing Stop in „Pro“.'),
        plan: f(3, 'Regelmäßige Käufe in der App, nicht in „Pro“.'),
        staking: f(3, 'Rund 26 Coins.'),
        coins: f(3, 'Rund 600 Coins.'),
      } },
    stocks: { homes: EU, fee: { fixed: 0 }, how: 'Nur Aktien und ETFs aus den USA, keine europäischen ETFs.', tax: { DE: false } },
    cash: 'separate', safety: 'Coins liegen getrennt und treuhänderisch; Kraken lässt seine Reserven regelmäßig nachweisen.',
    stress: { level: 1, text: 'Beim Absturz am 10.10.2025 war Kraken rund zwei Stunden schwer erreichbar.' },
    sources: [
      src('MiCA-Lizenz', 'https://blog.kraken.com/news/mica-license-central-bank-of-ireland'), src('Gebühren', 'https://www.kraken.com/pro/fees'), src('Bedingungen', 'https://www.kraken.com/legal/eea-terms'),
      src('US-Aktien', 'https://blog.kraken.com/product/equities/announcing-us-listed-stock-trading-for-eea-customers'), src('Auszahlung', 'https://support.kraken.com/articles/360030303832-overview-of-fees-on-kraken'),
      src('Störung 10.10.2025', 'https://tabchart.com/crypto-exchange-outages'),
      src('Futures', 'https://pro.kraken.com/de/perps/crypto-perpetuals'), src('Gebühr für Futures', 'https://perpfinder.com/exchanges/kraken'), src('Orderarten', 'https://www.kraken.com/pro/spot/order-types'), src('Sparplan', 'https://support.kraken.com/articles/recurring-orders'), src('Zahl der Coins', 'https://www.handelsblatt.com/vergleich/bitpanda-vs-kraken/'), src('Staking im Vergleich', 'https://www.handelsblatt.com/vergleich/krypto-staking-renditen/'),
    ],
  },
  {
    name: 'BISON', system: 'Börse Stuttgart', licence: 'Verwahrung mit Lizenz bei der Boerse Stuttgart Digital Custody (Deutschland)',
    crypto: { homes: ['DE', 'AT'], fee: { percent: 1.25 }, how: 'Keine Gebühr, sondern im Schnitt 1,25 % Kursaufschlag bei Bitcoin und Ethereum, 1,75 % bei anderen Coins.', wallet: true, can: {
        orders: f(3, 'Limit und Stop, höchstens 90 Tage gültig.'),
        plan: f(3, 'Beliebig viele Sparpläne ab 0,01 €.'),
        staking: f(2, 'Nur Ethereum und Solana.'),
        coins: f(1, 'Rund 60 bis 70 Coins.'),
      } },
    cash: 'separate', safety: 'Coins liegen treuhänderisch bei der Tochter der Börse Stuttgart. Wie Euro geschützt sind, war nicht zu finden.',
    stress: UNKNOWN,
    sources: [
      src('Gebühren', 'https://bisonapp.com/gebuehren/'), src('Verwahrung', 'https://support.bisonapp.com/hc/de/articles/4402641184657-Wie-werden-meine-Kryptow%C3%A4hrungen-verwahrt'), src('Bedingungen der Verwahrung', 'https://bisonapp.com/wp-content/uploads/2024/01/BISON_BSDC_AGB.pdf'),
      src('Stop Order', 'https://bisonapp.com/blog/stop-orders/'), src('Orderarten und Sparpläne', 'https://support.bisonapp.com/hc/de/articles/35590152145437-Kryptohandel-Order-Typen-Sparpl%C3%A4ne'), src('Presseinfo (Coins, Staking)', 'https://bisonapp.com/wp-content/uploads/2026/07/072026_BISON_Presskit-EN.pdf'),
    ],
  },
  {
    name: 'Trade Republic', system: 'Trade Republic', licence: 'Deutsche Bank unter Aufsicht der BaFin, Krypto nach MiCA zugelassen',
    crypto: { homes: ['DE', 'AT'], fee: { fixed: 1 }, spread: true, how: '', wallet: true, can: {
        orders: f(1, 'Krypto wird immer sofort zum nächsten Kurs gehandelt; Limit und Stop gibt es dafür nicht.'),
        plan: f(3, 'Kostenloser Sparplan ab 1 €.'),
        staking: f(2, 'Etwa 5 Coins, während der Laufzeit gesperrt.'),
        coins: f(1, 'Rund 50 Coins.'),
      } },
    stocks: { homes: ['DE', 'AT'], fee: { fixed: 1 }, how: 'Sparpläne sind kostenlos.', tax: { DE: true, AT: true }, can: {
        leverage: f(2, 'Knock-outs, Faktor-Zertifikate und Optionsscheine von vier Emittenten. Keine Futures.'),
        orders: f(3, 'Limit und Stop-Loss.'),
        plan: f(3, 'Kostenlos ab 1 €.'),
      } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert. Coins und Wertpapiere gehören dir und fallen nicht in die Insolvenzmasse.',
    stress: { level: 1, text: 'Im Börsensturz am 7.4.2025 gestört, am 18.3.2026 morgens kurz nicht erreichbar.' },
    sources: [
      src('Gebühren Krypto', 'https://support.traderepublic.com/de-de/436-Welche-Gebühren-fallen-beim-Handel-mit-Crypto-an'), src('Krypto', 'https://traderepublic.com/de-de/crypto'), src('Kundenvereinbarung', 'https://assets.traderepublic.com/assets/files/CA_DE-de.pdf'),
      src('Störung 7.4.2025', 'https://www.finanztip.de/daily/boersen-absturz-trade-republic-mit-problemen/'),
      src('Störung 18.3.2026', 'https://www.wiwo.de/technologie/digitale-welt/trade-republic-stoerung-neobroker-am-mittwochmorgen-kurzzeitig-nicht-erreichbar/100209489.html'), src('Steuer in Österreich', 'https://www.capitalo.at/depot/steuereinfach'),
      src('Orderarten bei Krypto', 'https://support.traderepublic.com/de-lu/1492-What-are-the-order-types-for-trading-Crypto'), src('Hebelprodukte', 'https://support.traderepublic.com/de-lu/1572-Was-sind-Knockouts,-Faktor_Zertifikate-und-Optionsscheine'), src('Stop-Loss bei Aktien', 'https://brokerchooser.com/invest-long-term/risk-management/stop-loss-order-trade-republic'), src('Sparpläne', 'https://www.justetf.com/de/vergleiche/neobroker/'), src('Staking im Vergleich', 'https://www.handelsblatt.com/vergleich/krypto-staking-renditen/'),
    ],
  },
  {
    name: 'Scalable Capital', system: 'Scalable Capital', licence: 'Deutsche Bank unter Aufsicht der BaFin',
    stocks: { homes: ['DE', 'AT'], fee: { fixed: 0.99 }, how: 'Gilt ohne Abo. Mit Abo für 4,99 € im Monat sind Käufe ab 250 € kostenlos. Sparpläne sind immer kostenlos.', tax: { DE: true }, can: {
        leverage: f(2, 'Knock-outs und andere Derivate von sieben Emittenten. Keine Futures.'),
        orders: f(3, 'Limit, Stop und Stop-Limit.'),
        plan: f(3, 'Kostenlos ab 1 €.'),
      } },
    cash: 'guarantee', safety: 'Euro sind je Bank bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir.',
    stress: { level: 1, text: 'Am 7.4.2025 gab es Probleme bei Anmeldung und Anzeige; Aufträge liefen laut Anbieter weiter.' },
    note: 'Krypto gibt es nur als Wertpapier, nicht als echte Coins. In Österreich soll die Steuer seit 8.10.2026 automatisch abgehen; die Quellen widersprechen sich.',
    sources: [
      src('Gebühren', 'https://de.scalable.capital/en/trading-costs'), src('Krypto', 'https://www.wiwo.de/vergleich/scalable-capital-bitcoin-kaufen/'), src('Störung 7.4.2025', 'https://www.stuttgarter-nachrichten.de/wissen/scalable-app-stoerung-mhsd-79213838.html'),
      src('Orderarten', 'https://help.scalable.capital/handeln-1541d52f/welche-ordertypen-stehen-mir-zur-verf%C3%BCgung-0436c7b3'), src('Derivate und Sparpläne', 'https://www.justetf.com/de/vergleiche/neobroker/'),
    ],
  },
  {
    name: 'Finanzen invest', system: 'Baader Bank', licence: 'Deutscher Broker, Depot bei der Baader Bank',
    crypto: { homes: ['DE'], fee: { percent: 1 }, spread: true, how: '', wallet: false },
    stocks: { homes: ['DE'], fee: { fixed: 0, small: { below: 500, extra: 1 } }, how: '', tax: { DE: true }, can: {
        leverage: f(2, 'Derivate, aber keine Futures belegt.'),
        orders: f(3, 'Limit, Stop und Trailing Stop.'),
        plan: f(3, 'Rund 10.000 Sparpläne.'),
      } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir. Coins verwahrt Tangany, ohne Einlagensicherung.',
    stress: UNKNOWN, note: 'Hieß früher finanzen.net zero.',
    sources: [
      src('Preisverzeichnis', 'https://mein.finanzen-zero.net/api/documents/20261101/ZERO_PLV_WERTPAPIERE'), src('Fakten zum Angebot', 'https://www.finanzen.net/ratgeber/allgemein/fakten-zu-finanzen-invest/'),
      src('Vergleich mit Traders Place', 'https://www.kritische-anleger.de/depots/traders-place-vs-finanzen-net-zero/'),
    ],
  },
  {
    name: 'Traders Place', system: 'Baader Bank', licence: 'Deutscher Broker, Depot bei der Baader Bank',
    crypto: { homes: ['DE'], fee: { percent: 0.9 }, spread: true, how: 'Die Quellen nennen 0,9 bis etwa 1 %.', wallet: null },
    stocks: { homes: ['DE'], fee: { fixed: 0, small: { below: 500, extra: 0.95 } }, how: '', tax: { DE: true }, can: {
        leverage: f(2, 'Derivate, aber keine Futures belegt.'),
        orders: f(3, 'Limit, Stop und Trailing Stop.'),
        plan: f(3, 'Je nach Quelle 2.000 bis 10.800 Sparpläne.'),
      } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir. Coins verwahrt Tangany, ohne Einlagensicherung.',
    stress: UNKNOWN,
    sources: [
      src('Test des Angebots', 'https://extraetf.com/krypto-broker/traders-place-krypto-broker-im-test'),
      src('Orderarten', 'https://tradersplace.de/service/service-tools/orderarten'), src('Vergleich mit Finanzen invest', 'https://www.kritische-anleger.de/depots/traders-place-vs-finanzen-net-zero/'),
    ],
  },
  {
    name: 'ING', system: 'ING', licence: 'Deutsche Bank unter Aufsicht der BaFin',
    stocks: { homes: ['DE'], fee: { fixed: 4.9, percent: 0.25 }, how: 'Höchstens 69,90 €, dazu je nach Handelsplatz bis 14,90 €. ETF-Sparpläne kostenlos.', tax: { DE: true }, can: {
        orders: f(3, 'Limit, Stop-Loss, Trailing Stop und Kombilimit.'),
        plan: f(3, 'ETF-Sparpläne kostenlos.'),
      } },
    cash: 'guarantee', safety: 'Euro sind bis 100.000 € gesetzlich gesichert, Wertpapiere gehören dir und lassen sich auf eine andere Bank übertragen.',
    stress: UNKNOWN, note: 'Krypto gibt es nur als Wertpapier, nicht als echte Coins.',
    sources: [
      src('Preise', 'https://www.ing.de/sparen-anlegen/direkt-depot/konditionen/'), src('Einlagensicherung', 'https://www.ing.de/wissen/einlagensicherung/'),
      src('Orderarten', 'https://www.ing.de/wertpapiere/ordertypen/'),
    ],
  },
  {
    name: 'Interactive Brokers', system: 'Interactive Brokers', licence: 'Broker unter Aufsicht der irischen Zentralbank; Krypto über zerohash',
    crypto: { homes: EU, fee: { percent: 0.18, min: 1.75, capPercent: 1 }, how: 'Elf Coins, ohne Kursaufschlag. Mindestens 1,75 US-Dollar, höchstens 1 %.', wallet: null, can: {
        coins: f(1, 'Elf Coins.'),
      } },
    stocks: { homes: ['DE', 'AT', 'CH', 'EEA'], fee: { percent: 0.05, min: 1.25 }, local: { CH: { percent: 0.05, min: 1.5 } }, how: 'Das Depot selbst kostet nichts.', tax: { DE: false }, can: {
        leverage: f(3, 'Optionen und Futures an vielen Börsen.'),
        orders: f(3, 'Limit, Stop und viele weitere Orderarten.'),
        plan: f(3, 'Regelmäßige Käufe von Aktien und ETFs aus den USA, Kanada und Europa.'),
      } },
    cash: 'separate', safety: 'Vermögen der Kunden ist getrennt. Statt der Einlagensicherung greift eine irische Entschädigung: 90 %, höchstens 20.000 €. Coins liegen bei zerohash.',
    stress: UNKNOWN, note: 'Umfangreich, eher für Geübte.',
    sources: [
      src('Gebühren Aktien', 'https://www.interactivebrokers.ie/de/pricing/commissions-stocks.php'), src('Gebühren Krypto', 'https://www.interactivebrokers.ie/en/pricing/commissions-crypto-assets.php'),
      src('Schutz der Kunden', 'https://www.interactivebrokers.com/support/faq/content/ibkr-ireland-account-protected-126537062'),
      src('Optionen und Futures', 'https://www.interactivebrokers.ie/en/trading/products-options.php'), src('Stop-Orders', 'https://www.interactivebrokers.ie/en/trading/orders/stop.php'), src('Regelmäßige Käufe', 'https://www.interactivebrokers.ie/en/trading/recurring-investments.php'),
    ],
  },
  {
    name: 'flatex', system: 'flatex', licence: 'Deutsche Bank unter Aufsicht der BaFin, in Österreich aktiv',
    stocks: { homes: ['AT'], fee: { fixed: 5.9 }, how: 'Bis 3.500 €, dazu Gebühren der Börse. Sparplan 1,50 €.', tax: { AT: true }, can: {
        leverage: f(2, 'Optionsscheine, Knock-outs und CFDs. Ob es Optionen gibt, ist widersprüchlich beschrieben.'),
        orders: f(3, 'Limit, Stop-Loss, Trailing Stop und OCO.'),
        plan: f(3, 'ETF- und Aktien-Sparpläne.'),
      } },
    cash: 'guarantee', safety: 'Bank mit gesetzlicher Einlagensicherung bis 100.000 €, Wertpapiere gehören dir.',
    stress: UNKNOWN, note: 'Gemeint ist das Angebot für Österreich.',
    sources: [
      src('Vergleich der Gebühren', 'https://finanzinfo.at/trading/online-broker/'), src('Test', 'https://www.capitalo.at/anbieter/flatex/produkte/depot'), src('Steuer in Österreich', 'https://www.capitalo.at/depot/steuereinfach'),
      src('Hebelprodukte', 'https://www.flatex.at/fileadmin/dateien_flatex/pdf/recht/produktinformation_hebelprodukte.pdf'), src('Stop-Loss', 'https://brokerchooser.com/de/invest-long-term/risk-management/stop-loss-order-flatex'), src('Sparpläne', 'https://www.broker-test.at/sparplan/etf/'),
    ],
  },
  {
    name: 'DADAT', system: 'DADAT', licence: 'Österreichische Bank',
    stocks: { homes: ['AT'], fee: { fixed: 3.9, percent: 0.1 }, how: 'Handel an der Börse Wien.', tax: { AT: true }, can: {
        leverage: f(2, 'Optionsscheine, Zertifikate und Hebelprodukte. Ob es Futures gibt, ist widersprüchlich beschrieben.'),
        orders: f(3, 'Stop-Loss und Stop-Limit.'),
        plan: f(3, 'ETF-Sparpläne, 0,75 € plus 0,175 % je Kauf.'),
      } },
    cash: 'guarantee', safety: 'Bank mit gesetzlicher Einlagensicherung bis 100.000 €, Wertpapiere gehören dir.',
    stress: UNKNOWN, note: 'Krypto gibt es seit Dezember 2025 über eine eigene Tochter; deren Gebühr war nicht zu finden.',
    sources: [
      src('Vergleich der Gebühren', 'https://finanzinfo.at/trading/online-broker/'), src('Steuer und Angebot', 'https://www.capitalo.at/anbieter/dadat'),
      src('Orderarten', 'https://www.dad.at/boerse-depot/features/orderarten'), src('Hebelprodukte', 'https://www.dad.at/service/service/konditionen/wertpapierdepot'), src('Sparpläne', 'https://etfdepot.at/vergleich/dadat-vs-flatex/'),
    ],
  },
  {
    name: 'Yuh', system: 'Swissquote', licence: 'App der Schweizer Bank Swissquote unter Aufsicht der FINMA',
    crypto: { homes: ['CH'], fee: { percent: 1 }, how: '', wallet: false, can: {
        plan: f(1, 'Sparpläne gibt es nur für Aktien und ETFs.'),
        coins: f(1, 'Rund 35 Coins.'),
      } },
    stocks: { homes: ['CH'], fee: { percent: 0.5, min: 1 }, how: 'Das Depot selbst kostet nichts, ein Währungswechsel 0,95 %.', can: {
        leverage: f(1, 'Keine Optionen und Futures.'),
        plan: f(3, '31 Sparplan-Produkte ab 10 CHF.'),
      } },
    cash: 'guarantee', safety: 'Franken sind bis 100.000 CHF gesichert, zusammen mit einem Konto bei Swissquote. Wertpapiere gehören dir.',
    stress: UNKNOWN,
    sources: [
      src('Vergleich mit Swissquote', 'https://thepoorswiss.com/de/yuh-vs-swissquote/'), src('Broker-Vergleich Schweiz', 'https://www.sparkojote.ch/broker-vergleich-schweiz/'), src('Auszahlung von Krypto', 'https://www.becomewealthy.ch/en/post/swissquote-crypto'),
      src('Test', 'https://thepoorswiss.com/yuh-review/'), src('Sparpläne und Coins', 'https://www.becomewealthy.ch/en/post/review-yuh'),
    ],
  },
  {
    name: 'Swissquote', system: 'Swissquote', licence: 'Schweizer Bank unter Aufsicht der FINMA',
    crypto: { homes: ['CH'], fee: { percent: 1 }, how: 'Bei großem Umsatz weniger; Auszahlung auf die eigene Wallet etwa 10 US-Dollar.', wallet: true, can: {
        leverage: f(3, 'Futures auf Bitcoin und Ethereum über die Börse CME, 10 US-Dollar je Kontrakt.'),
        plan: f(3, 'Sparplan auch für Coins.'),
        staking: f(2, 'Vier Coins, darunter Ethereum und Solana.'),
        coins: f(1, 'Rund 50 Coins.'),
      } },
    stocks: { homes: ['CH'], fee: { steps: [{ upTo: 500, fee: 3 }, { upTo: 1000, fee: 5 }, { upTo: Infinity, fee: 9 }] }, how: 'Gilt für „ETF Leaders“ an der SIX; Aktien und andere ETFs sind teurer. Dazu Depotgebühr, je nach Quelle 60 bis 200 CHF im Jahr.', can: {
        leverage: f(3, 'Optionen und Futures, dazu über 90.000 Hebelprodukte.'),
        plan: f(3, 'Sparplan für Aktien und ETFs.'),
      } },
    cash: 'guarantee', safety: 'Franken sind bis 100.000 CHF gesichert, zusammen mit einem Konto bei Yuh. Wertpapiere gehören dir.',
    stress: UNKNOWN,
    sources: [
      src('Gebühren ETF', 'https://www.swissquote.com/de-ch/private/trade/pricing/securities/etfs'), src('Gebühren im Überblick', 'https://liebefinanzen.ch/swissquote-gebuehren/'), src('Wallet', 'https://www.swissquote.com/en-ch/private/trade/products/cryptocurrencies/wallet'),
      src('Optionen und Futures', 'https://www.swissquote.com/en-mea/private/trade/pricing/commissions/options-futures'), src('Hebelprodukte', 'https://www.swissquote.com/en-ch/private/inspire/blog/markets-instruments/swiss-dots-leverage-products-your-complete-guide-smart'), src('Sparplan', 'https://www.swissquote.com/en-ch/private/invest/products/saving-plan'), src('Staking', 'https://www.swissquote.com/en-ch/private/trade/products/crypto-staking'),
    ],
  },
  {
    name: 'Saxo', system: 'Saxo', licence: 'Schweizer Bank unter Aufsicht der FINMA',
    stocks: { homes: ['CH'], fee: { percent: 0.08, min: 3 }, how: 'Gilt an der Schweizer Börse. Das Depot selbst kostet nichts.', can: {
        leverage: f(3, 'Futures und CFDs.'),
        orders: f(3, 'Stop-Limit, bei Futures je nach Börse.'),
        plan: f(3, '„AutoInvest“ mit über 100 ETFs, nur ganze Anteile.'),
      } },
    cash: 'guarantee', safety: 'Franken sind bis 100.000 CHF gesichert, Wertpapiere gehören dir.',
    stress: UNKNOWN,
    sources: [
      src('Broker-Vergleich Schweiz', 'https://www.sparkojote.ch/broker-vergleich-schweiz/'), src('Bester Broker Schweiz', 'https://liebefinanzen.ch/en/best-broker-switzerland/'),
      src('Futures und Stop-Orders', 'https://www.home.saxo/en-ch/rates-and-conditions/futures/trading-conditions'), src('Sparplan', 'https://www.sparkojote.ch/etf-sparplan-schweiz/'),
    ],
  },
];

/** Bekannte Namen, die der Finder nicht vorschlägt, mit Grund. */
export const LEFT_OUT: { name: string; purposes: Purpose[]; reason: string; source: Source }[] = [
  { name: 'Binance', purposes: ['crypto', 'both'], reason: 'Hat keine MiCA-Lizenz und nimmt seit dem 1.7.2026 keine neuen Kunden aus der EU.', source: src('Coinpaprika', 'https://coinpaprika.com/news/binance-lost-eu-license-kept-users-esma/') },
  { name: 'Bitget', purposes: ['crypto', 'both'], reason: 'Beim Hebeln weltweit eine der stärksten Börsen, steht aber für Deutschland, Österreich und Frankreich auf der eigenen Sperrliste und nimmt seit dem 16.1.2026 keine neuen Kunden aus Deutschland. Die MiCA-Lizenz vom Dezember 2026 gilt bisher nur in Österreich und nicht für Futures. Am 24.9.2026 wurden rund 388 Mio. US-Dollar gestohlen; laut Bitget trug das der eigene Schutzfonds, seit dem 2.10.2026 sind Auszahlungen wieder möglich.', source: src('Cryptoticker', 'https://cryptoticker.io/en/bitget-eu-mica-licence/') },
  { name: 'Bitstamp', purposes: ['crypto'], reason: 'Hat eine MiCA-Lizenz (Luxemburg), aber die Quellen nennen Gebühren zwischen 0,40 und 0,95 %.', source: src('Gebühren', 'https://www.bitstamp.net/fee-schedule/') },
];
