import { AccountType, ApiProviderKey } from '../../core/api/models';

/** Zugang für den automatischen Abruf, den die App selbst beherrscht. */
export interface ApiAccess {
  key: ApiProviderKey;
  steps: string[];
}

/** Weg zur Datei mit allen Buchungen. */
export interface ExportGuide {
  /** Belegte Schritte im Konto des Anbieters; leer, wenn kein Weg belegt ist (dann hilft die allgemeine Suche nach Begriffen). */
  steps: string[];
  /** Offizielle Hilfeseite; Menüs ändern sich, sie ist im Zweifel aktueller. */
  help?: string;
  /** Ob die App diese Datei direkt liest; sonst führt der Weg über die allgemeine Vorlage. */
  direct: boolean;
}

/** Bekannter Anbieter: füllt Art, Plattform und Land und erklärt, wo Kennung, Datei und Zugang stehen. */
export interface Provider {
  label: string;
  name: string;
  type: AccountType;
  platform: string;
  /** Sitz der Gesellschaft, mit der Kunden aus Deutschland heute den Vertrag haben; `null`, wenn das nicht sicher ist. */
  country: string | null;
  /** Datei in `public/logos` ohne Endung; ohne Logo erscheinen die Anfangsbuchstaben. */
  logo?: string;
  /** Andere Schreibweisen und frühere Namen für die Suche. */
  aliases?: string[];
  identifierLabel: string;
  identifierHint: string;
  /** Zugang für den automatischen Abruf; fehlt er, erklärt `manualHint`, wie die Daten aktuell bleiben. */
  api?: ApiAccess;
  /** Verbindung über die gesetzliche Kontoschnittstelle: Guthaben und Bewegungen, aber kein Depot. */
  bank?: boolean;
  /** Depot, Guthaben und Kurse bringt ein Skript über das offizielle Programm des Brokers. */
  script?: boolean;
  /** Der Anbieter hat eine Schnittstelle, die App kann sie aber noch nicht abrufen. */
  foreignApi?: boolean;
  export: ExportGuide;
  /** Besonderheit, die man vor dem Anlegen wissen sollte. */
  note?: string;
  manualHint?: string;
}

const NO_ID = 'Findest du keine Kunden-ID im Profil oder auf Abrechnungen, genügt die E-Mail-Adresse, mit der du dort angemeldet bist.';
const DEPOT = 'Depot- oder Kundennummer; sie steht auf Abrechnungen und Steuerbescheinigung.';
const ADDRESS = 'Nur die öffentliche Empfangsadresse eintragen, niemals Seed-Phrase oder privaten Schlüssel.';

type Entry = Partial<Provider> & Pick<Provider, 'name'> & { steps?: string[]; help?: string; direct?: boolean };

const make = (type: AccountType, identifierLabel: string, identifierHint: string) => ({ steps, help, direct, ...e }: Entry): Provider => ({
  label: e.name, type, platform: e.name, country: null, identifierLabel, identifierHint,
  export: { steps: steps ?? [], help, direct: direct ?? false },
  ...e,
});
const exchange = make('Exchange', 'Kunden-ID / UID', NO_ID);
const broker = make('Broker', 'Depotnummer', DEPOT);
const wallet = make('Wallet', 'Öffentliche Wallet-Adresse', ADDRESS);
const bankAccount = make('Bank', 'IBAN (optional)', 'Bleibt leer: Beim Verbinden trägt die App die IBAN selbst ein.');
/** Bankkonten zeigen nur Guthaben und Umsätze; der Weg ist bei allen derselbe. */
const bank = (name: string, e: Partial<Provider> = {}) => bankAccount({ name, country: 'DE', bank: true, ...e });

/**
 * Bekannte Anbieter. Die Wege stammen aus den Hilfeseiten der Anbieter und aus Anleitungen von Steuerprogrammen
 * (Stand Dezember 2026, siehe docs/04-importe.md); wo kein Weg belegt ist, bleibt `steps` leer, statt etwas zu raten.
 */
export const PROVIDERS: Provider[] = [
  // Diese Anbieter liest die App direkt oder ruft sie ab.
  broker({
    name: 'Trade Republic', platform: 'TradeRepublic', country: 'DE', logo: 'trade-republic', aliases: ['TR'],
    identifierLabel: 'Depot- oder Kundennummer',
    identifierHint: 'Steht auf der Jahressteuerbescheinigung und den Abrechnungen (PDF) von Trade Republic.',
    bank: true,
    manualHint: 'Käufe und Verkäufe gibt Trade Republic nur als Datei heraus. Lade ab und zu einen neuen Export hoch, spätestens vor der Steuererklärung; dein Guthaben kommt auf Wunsch von selbst.',
    direct: true,
    steps: ['In der App auf dein Profil tippen, dann „Kontoauszüge“ und „Transaktionsexport“.', '„Alle Transaktionen“ wählen, die Datei erstellen und unverändert hochladen.'],
  }),
  broker({
    name: 'Scalable Capital', platform: 'Scalable', country: 'DE', logo: 'scalable',
    identifierHint: 'Die Depotnummer genügt; eine Kunden-ID brauchst du nicht. Sie steht auf Abrechnungen und Steuerbescheinigung.',
    script: true,
    manualHint: 'Für die Steuer zählt der Export. Lade ab und zu einen neuen hoch, spätestens vor der Steuererklärung; Depot und Guthaben kommen auf Wunsch von selbst.',
    direct: true,
    steps: ['Im Browser anmelden und „Transaktionen“ öffnen.', 'Keinen Filter setzen, alle Buchungen auswählen und „CSV exportieren“ klicken. Im kostenlosen FREE Broker fehlt dieser Knopf.'],
    help: 'https://help.scalable.capital/kontoverwaltung-f3197dc7',
  }),
  exchange({
    name: 'Bitget', country: 'SC', logo: 'bitget',
    identifierLabel: 'UID',
    identifierHint: 'Wird automatisch übernommen, sobald ein API-Key hinterlegt ist. Sonst steht sie in deinem Bitget-Profil.',
    api: {
      key: 'bitget',
      steps: [
        'In Bitget unter API-Verwaltung einen neuen API-Key anlegen und nur Leserechte anhaken.',
        'Die Passphrase legst du dabei selbst fest; notiere sie.',
        'Key, Secret und Passphrase gleich kopieren; du trägst sie beim Verbinden ein. Die UID übernimmt die App danach selbst.',
      ],
    },
    direct: true,
    steps: ['Auf der Website anmelden (in der App geht es nicht) und den Kontoverlauf („Asset History“) mit der Downloadseite öffnen.', 'Größtmöglichen Zeitraum und CSV wählen; das ZIP unverändert hochladen.'],
    help: 'https://www.bitget.com/support/articles/12560603824169',
    note: 'Der automatische Abruf reicht nur 90 Tage zurück. Lade deshalb einmal einen vollständigen Export hoch.',
  }),
  exchange({
    name: 'Bitvavo', country: 'NL', logo: 'bitvavo',
    identifierLabel: 'Kunden-ID',
    identifierHint: 'Steht in deinem Bitvavo-Konto unter den Einstellungen oder auf Dokumenten von Bitvavo.',
    api: {
      key: 'bitvavo',
      steps: [
        'In Bitvavo in den Einstellungen unter API einen neuen API-Key anlegen und nur das Leserecht anhaken, nicht Handeln oder Auszahlen.',
        'Key und Secret gleich kopieren; das Secret wird später nicht mehr angezeigt.',
        'Beides trägst du beim Verbinden ein.',
      ],
    },
    direct: true,
    steps: ['Auf der Website anmelden (in der App geht es nicht) und den Transaktionsverlauf öffnen.', 'Oben rechts auf „Exportieren“ und die CSV mit dem gesamten Verlauf wählen.'],
    help: 'https://support.bitvavo.com/hc/en-us/articles/24858391166097-How-can-I-view-and-download-my-transaction-history-and-balance-statement',
  }),
  exchange({
    name: 'Bybit', country: 'AT', logo: 'bybit', aliases: ['Bybit EU', 'By Bit'],
    identifierLabel: 'UID',
    identifierHint: 'Wird automatisch übernommen, sobald ein API-Key hinterlegt ist. Sonst auf der Website mit der Maus auf das Profilsymbol oben rechts gehen; die UID steht im Menü.',
    api: {
      key: 'bybit',
      steps: [
        'Auf der Website über das Profilsymbol „API“ öffnen und einen neuen Key anlegen. Wähle „System-generated API Keys“.',
        'Als Verwendung „API Transaction“ und als Recht „Read-Only“ wählen. Dann alle Bereiche anhaken, damit keine Buchung fehlt. Bietet dir bybit.eu das nicht an, nimm den Weg per Datei.',
        'Key und Secret gleich kopieren, du trägst sie beim Verbinden ein; das Secret zeigt Bybit nur einmal. Ohne feste IP-Adresse läuft der Key nach drei Monaten ab.',
      ],
    },
    direct: true,
    steps: ['Auf der Website unter „Assets“ das „Unified Trading Account“ öffnen.', 'Dort „History Records“, dann „Transaction Log“ und „Export“ wählen (CSV). Eine Datei umfasst höchstens ein Jahr, also je Jahr eine erstellen und unverändert hochladen.'],
    help: 'https://www.bybit.com/en/help-center/article/How-to-Self-Export-Account-Data',
    note: 'bybit.eu (Wien) und das frühere bybit.com sind getrennte Plattformen. Warst du auf beiden, lege zwei Konten an, jedes mit eigenem Key. Der Abruf reicht zwei Jahre zurück; Älteres kommt über den Export. Darin stehen Käufe, Verkäufe und Futures, aber keine Ein- und Auszahlungen.',
  }),
  exchange({
    name: 'Kraken', country: 'IE', logo: 'kraken',
    identifierLabel: 'Öffentliche Konto-ID (Public Account ID)',
    identifierHint: 'Wird automatisch übernommen, sobald ein API-Key hinterlegt ist. Sonst: 16 Zeichen, beginnt mit „AA“, auf der Website über das Profilsymbol unter „Account“.',
    api: {
      key: 'kraken',
      steps: [
        'Auf der Website von Kraken (nicht Kraken Pro) in den Einstellungen „API“ öffnen und einen neuen Key anlegen.',
        'Nur „Query Funds“ und „Query ledger entries“ anhaken. Startdatum, Enddatum und Ablauf leer lassen, sonst fehlen Buchungen.',
        'API-Key und Private Key gleich kopieren, du trägst sie beim Verbinden ein; den Private Key zeigt Kraken nur einmal.',
      ],
    },
    direct: true,
    steps: ['Auf der Website über das Profilsymbol „Documents“ öffnen und einen neuen Export anlegen.', '„Ledgers“, den ganzen Zeitraum und CSV wählen. Die Datei steht nach Minuten bis Tagen dort zum Download.'],
    help: 'https://support.kraken.com/de/articles/208267878-how-to-export-your-account-history',
    note: 'Der erste Abruf holt deinen ganzen Verlauf. Kraken erlaubt nur wenige Anfragen, bei tausenden Buchungen dauert das einige Minuten. Handelst du auch bei Kraken Futures, lege dafür ein eigenes Konto „Kraken Futures“ an.',
  }),
  exchange({
    name: 'Kraken Futures', country: 'IE', logo: 'kraken', aliases: ['Kraken Derivatives', 'Crypto Facilities'], identifierLabel: 'Konto-ID',
    identifierHint: 'Wird automatisch übernommen, sobald ein API-Key hinterlegt ist.',
    api: {
      key: 'kraken-futures',
      steps: [
        'Bei Kraken das Konto für Futures („Derivatives“) öffnen, oben rechts auf deinen Namen, dann „Settings“ und „Create Key“. Ein Key von Kraken selbst passt hier nicht.',
        'Bei „General API“ die Einstellung „Read Only“ wählen, bei „Withdrawal API“ die Einstellung „No Access“.',
        'API-Key und Private Key gleich kopieren, du trägst sie beim Verbinden ein; den Private Key zeigt Kraken nur einmal.',
      ],
    },
    steps: ['Auf Kraken Pro die Seite für Exporte öffnen und bei „Product“ „Derivatives“ wählen.', 'Den ganzen Zeitraum wählen und den Export anfordern.'],
    note: 'Coins und Geld, die du zwischen Kraken und Kraken Futures verschiebst, ordnet die App zu, wenn beide Konten hier stehen.',
  }),
  exchange({
    name: 'Coinbase', country: 'LU', logo: 'coinbase',
    api: {
      key: 'coinbase',
      steps: [
        'Auf portal.cdp.coinbase.com mit deinem Coinbase-Konto anmelden, „API Keys“ öffnen und einen „Secret API Key“ anlegen.',
        'Nur das Recht „View“ anhaken. In den erweiterten Einstellungen als Signatur „ECDSA“ wählen, nicht „Ed25519“.',
        'Name und privaten Schlüssel gleich kopieren, den Schlüssel mit den Zeilen „BEGIN“ und „END“; du trägst beides beim Verbinden ein. Coinbase zeigt ihn nur einmal.',
      ],
    },
    direct: true,
    steps: ['Auf der Website über das Profilsymbol zu „Settings“, „Accounts“, „Statements“.', 'Einen eigenen Auszug über alle Coins und den ganzen Zeitraum als CSV erstellen.'],
    help: 'https://help.coinbase.com/en-gb/coinbase/taxes/tools/statements',
  }),

  // Börsen, deren Buchungen über die allgemeine Vorlage kommen.
  exchange({
    name: 'Binance', logo: 'binance', foreignApi: true,
    identifierLabel: 'Nutzer-ID (UID)',
    identifierHint: 'Auf der Website über das Profilsymbol zum Dashboard; die ID steht ganz oben. In der App steht sie im Profil.',
    steps: ['Auf der Website über das Wallet-Symbol „Transaction History“ öffnen und auf das Export-Symbol klicken.', '„Export Transaction Records“ wählen, bei Konto und Coin „All“. Ein Export umfasst höchstens ein Jahr, also je Jahr einen erstellen.'],
    help: 'https://www.binance.com/de/support/faq/detail/e23f61cafb5a4307bfb32506bd39f89d',
    note: 'Berichten zufolge schränkt Binance Konten in der EU seit Juli 2026 ein. Sichere deine vollständige Historie, solange du dich anmelden kannst.',
  }),
  exchange({
    name: 'OKX', country: 'MT', logo: 'okx', aliases: ['OKEx'], foreignApi: true, identifierLabel: 'UID',
    steps: ['Auf der Website unter „Assets“ das „Order Center“ öffnen, dort „Trading history“ und „Download“ wählen.', 'Dasselbe unter „Funding history“ für Ein- und Auszahlungen.'],
    help: 'https://www.okx.com/help/how-do-i-download-my-statements',
  }),
  exchange({
    name: 'KuCoin', logo: 'kucoin', foreignApi: true, identifierLabel: 'UID',
    steps: ['Auf der Website das „Order Center“ öffnen und „Export More“ klicken.', 'Je Art (Spot, Futures, …) einen Export als CSV erstellen; einer umfasst höchstens ein Jahr.'],
    help: 'https://www.kucoin.com/support/14047696578841',
  }),
  exchange({
    name: 'Crypto.com', country: 'MT', logo: 'crypto-com', aliases: ['Cryptocom', 'CDC'], foreignApi: true,
    steps: ['In der App auf der Seite „Konten“ das Verlaufssymbol und dann „Export“ antippen.', 'Zeitraum (höchstens drei Jahre je Datei) wählen und als CSV exportieren.'],
    help: 'https://help.crypto.com/de/articles/3438579-wie-exportiere-ich-meinen-transaktionsverlauf-app',
  }),
  exchange({
    name: 'Bitpanda', country: 'AT', logo: 'bitpanda', foreignApi: true,
    steps: ['Auf der Website über das Kontosymbol oben rechts „Verlauf“ öffnen.', '„Exportieren“ und CSV wählen.'],
    help: 'https://support.bitpanda.com/hc/en-us/articles/360000122759',
  }),
  exchange({
    name: 'BISON', country: 'DE', logo: 'bison', aliases: ['Bison App', 'Börse Stuttgart'],
    steps: ['In der App unter „Konto“ die „Berichte“ öffnen und die „Transaktionshistorie (CSV)“ anfordern.', 'Sie kommt per E-Mail. Öffne sie nicht vorher in Excel, das kann die Datei verändern.'],
    help: 'https://support.bisonapp.com/hc/en-gb/articles/35998662174237-Your-Transaction-History-CSV-How-to-Use-It-Correctly',
  }),
  exchange({
    name: 'Bitcoin.de', country: 'DE', aliases: ['Bitcoinde'], foreignApi: true,
    steps: ['Oben rechts „mein Bitcoin.de“ und dann „Kontoauszug“ öffnen.', 'Coin und ganzen Zeitraum wählen, anzeigen und die CSV laden. Das brauchst du für jeden Coin einzeln.'],
  }),
  exchange({
    name: 'Bitstamp', country: 'LU', logo: 'bitstamp', foreignApi: true,
    identifierLabel: 'User ID', identifierHint: 'Über das Profilsymbol in den Einstellungen („Settings“).',
    steps: ['Die Seite „Transactions“ und dort „Open export options“ öffnen.', 'Alle Arten, alle Währungen und den ganzen Zeitraum wählen, dann „Export selection“.'],
  }),
  exchange({
    name: 'Gate', logo: 'gate-io', aliases: ['Gate.io'], foreignApi: true, identifierLabel: 'UID',
    steps: ['Auf der Website über das Wallet-Symbol „Transaction History“ öffnen.', 'Handel, Einzahlungen und Auszahlungen einzeln exportieren; je Datei ist der Zeitraum begrenzt.'],
    help: 'https://www.gate.com/help/guide/faq/22376',
  }),
  exchange({
    name: 'MEXC', logo: 'mexc', foreignApi: true, identifierLabel: 'UID',
    steps: ['Ganz unten auf der Website das „Help Center“ und dort „Account Data Export“ öffnen.', 'Der Export reicht nur etwa 540 Tage zurück. Ältere Daten musst du beim Support anfragen.'],
    help: 'https://www.mexc.com/support/articles/7574844625817',
  }),
  exchange({
    name: 'Bitfinex', country: 'VG', foreignApi: true,
    steps: ['In den Berichten („Reports“) die „Ledgers“ öffnen und den ganzen Zeitraum wählen.', '„Export“ klicken; die CSV kommt per E-Mail.'],
    help: 'https://support.bitfinex.com/hc/en-us/articles/900001186886-What-is-my-Wallet-History-on-Bitfinex',
  }),
  exchange({
    name: 'BingX', logo: 'bingx', foreignApi: true, identifierLabel: 'UID',
    steps: ['Im Profilmenü „Data Export“ öffnen.', '„Transaction History“ und „Order History“ exportieren; die Daten reichen höchstens ein Jahr zurück.'],
  }),
  exchange({
    name: 'Nexo', logo: 'nexo',
    steps: ['Auf der Website den Reiter „Transactions“ öffnen.', 'Ganzen Zeitraum, alle Arten und alle Coins wählen, dann „Export“.'],
  }),
  exchange({ name: 'HTX', aliases: ['Huobi'], foreignApi: true, identifierLabel: 'UID' }),
  exchange({ name: 'Gemini', logo: 'gemini', foreignApi: true }),
  exchange({ name: 'BSDEX', country: 'DE', aliases: ['Börse Stuttgart Digital Exchange'] }),
  exchange({
    name: 'Relai', country: 'CH',
    steps: ['In der App dein Profil und dort die Transaktionshistorie öffnen.', 'Als CSV exportieren.'],
  }),
  exchange({
    name: '21bitcoin', country: 'AT', logo: '21bitcoin', aliases: ['21 Bitcoin'],
    steps: ['In der App „Aktivitäten“ öffnen und auf das Download-Symbol tippen.', 'Den ganzen Zeitraum als CSV laden.'],
  }),

  // Broker und Depots
  // Heißt seit 2026 anders; die Plattform bleibt, damit bestehende Konten zugeordnet bleiben.
  broker({ name: 'Finanzen invest', platform: 'finanzen.net zero', country: 'DE', logo: 'finanzen-zero', aliases: ['Gratisbroker', 'finanzen zero', 'zero'] }),
  broker({ name: 'Traders Place', country: 'DE' }),
  broker({ name: 'Smartbroker+', country: 'DE', logo: 'smartbroker', aliases: ['Smartbroker'] }),
  broker({
    name: 'ING', country: 'DE', logo: 'ing', aliases: ['ING DiBa', 'Diba'],
    steps: ['Im Banking die Umsätze des Depots öffnen und den ganzen Zeitraum wählen.', 'Unten auf der Seite „Exportieren“ klicken.'],
    help: 'https://www.ing.de/hilfe/banking/',
  }),
  broker({ name: 'comdirect', country: 'DE', logo: 'comdirect' }),
  broker({ name: 'Consorsbank', country: 'DE', logo: 'consorsbank', aliases: ['Cortal Consors'] }),
  broker({ name: 'DKB', country: 'DE', logo: 'dkb', aliases: ['Deutsche Kreditbank'] }),
  broker({ name: 'flatex', country: 'DE' }),
  broker({ name: 'DADAT', country: 'AT', aliases: ['DADAT Bank'] }),
  broker({ name: 'Swissquote', country: 'CH' }),
  broker({ name: 'Yuh', country: 'CH' }),
  broker({ name: 'Saxo', country: 'CH', aliases: ['Saxo Bank'] }),
  broker({
    name: 'DEGIRO', country: 'DE', logo: 'degiro',
    steps: ['Den Bereich „Transaktionen“ öffnen und nur nach dem Datum filtern (ganzer Zeitraum).', 'Als CSV exportieren.'],
  }),
  broker({ name: 'justTRADE', country: 'DE' }),
  broker({ name: 'S Broker', country: 'DE', logo: 'sbroker', aliases: ['Sparkassen Broker', 'Sparkasse'] }),
  broker({ name: 'N26', country: 'DE', logo: 'n26', identifierLabel: 'IBAN oder Kundennummer', identifierHint: 'Die IBAN steht in der App bei deinen Kontodaten und auf jedem Kontoauszug.' }),
  broker({
    name: 'Revolut', country: 'LT', logo: 'revolut', identifierLabel: 'IBAN oder Kundennummer', identifierHint: 'Die IBAN steht in der App bei deinen Kontodaten und auf jedem Kontoauszug.',
    steps: ['In der App unten „Krypto“ öffnen und einen Coin wählen.', '„Auszug“ antippen, den ganzen Zeitraum wählen und erstellen.'],
    help: 'https://help.revolut.com/de-DE/help/profile-and-plan/more-help-with-my-account/tax-declaration/question-what-is-the-consolidated-statement/',
  }),
  broker({
    name: 'eToro', country: 'CY', logo: 'etoro', identifierLabel: 'Nutzername oder Kundennummer', identifierHint: 'Dein Nutzername steht im Profil und oben auf dem Kontoauszug.',
    steps: ['Unter „Settings“, „Account“ neben „Account Statement“ auf „View“ klicken.', 'Ganzen Zeitraum wählen und oben rechts das Excel-Symbol anklicken.'],
  }),
  broker({
    name: 'Interactive Brokers', country: 'IE', logo: 'interactive-brokers', aliases: ['IBKR', 'IB'],
    identifierLabel: 'Kontonummer', identifierHint: 'Beginnt mit „U“ und steht auf jedem Kontoauszug.',
    steps: ['Im Kundenportal bei den Berichten einen Umsatzbericht („Activity Statement“) erstellen.', 'Als Format CSV wählen.'],
  }),

  // Wallets
  wallet({
    name: 'Ledger', logo: 'ledger', aliases: ['Ledger Live', 'Ledger Nano', 'Ledger Wallet'],
    steps: ['Am Computer (nicht am Handy) in der Ledger-App die Einstellungen und dort „Konten“ öffnen.', 'Bei „Operation history“ die Konten wählen und als CSV speichern.'],
  }),
  wallet({
    name: 'Trezor', logo: 'trezor', aliases: ['Trezor Suite'],
    steps: ['In Trezor Suite das Konto des Coins öffnen und zu den Transaktionen gehen.', 'Über das Menü mit den drei Punkten als CSV exportieren, für jeden Coin einzeln.'],
    help: 'https://trezor.io/guides/trezor-suite/addresses-transaction-history',
  }),
  wallet({
    name: 'BitBox', logo: 'bitbox', aliases: ['BitBox02', 'Shift Crypto'],
    steps: ['In der BitBoxApp das Konto öffnen und oben rechts „Kontoinformationen“ wählen.', '„Transaktionen exportieren“ klicken, für jedes Konto einzeln.'],
    help: 'https://support.bitbox.swiss/en_US/transaction-history-view-search-export',
  }),
  wallet({
    name: 'MetaMask', logo: 'metamask',
    steps: ['MetaMask hat keinen eigenen Export. Öffne für Ethereum etherscan.io und suche deine Adresse.', 'Unter den Transaktionen „Download CSV Export“ wählen.'],
    help: 'https://support.metamask.io/de/manage-crypto/taxes/transaction-history-reporting/',
  }),
  wallet({
    name: 'Phantom', logo: 'phantom',
    steps: ['Für Solana auf solscan.io deine Adresse suchen, „Transfers“ öffnen und die CSV exportieren.', 'Für Ethereum geht dasselbe auf etherscan.io.'],
    help: 'https://help.phantom.com/hc/en-us/articles/38384705854483-Export-your-transaction-history-for-taxes',
  }),
  wallet({
    name: 'Exodus', logo: 'exodus',
    steps: ['Am Computer den Verlauf öffnen und im Menü „Export All Transactions“ wählen.', 'Die CSV liegt danach im Ordner „exodus-exports“ auf dem Desktop.'],
    help: 'https://www.exodus.com/support/en/articles/8598673-how-do-i-export-my-transaction-history',
  }),
  wallet({ name: 'Trust Wallet', logo: 'trust' }),
  wallet({ name: 'Electrum', logo: 'electrum' }),

  // Bankkonten: Ob der Dienst die Bank anbietet und wie sie dort genau heißt, zeigt er erst beim Verbinden.
  bank('Sparkasse', { logo: 'sbroker', aliases: ['Kreissparkasse', 'Stadtsparkasse'] }),
  bank('Volksbank Raiffeisenbank', { platform: 'Volksbank', aliases: ['VR Bank', 'Raiffeisenbank'] }),
  bank('ING', { logo: 'ing', aliases: ['ING DiBa', 'Diba'] }),
  bank('DKB', { logo: 'dkb', aliases: ['Deutsche Kreditbank'] }),
  bank('comdirect', { logo: 'comdirect' }),
  bank('Commerzbank'),
  bank('Deutsche Bank'),
  bank('Postbank'),
  bank('N26', { logo: 'n26' }),
  bank('Revolut', { logo: 'revolut', country: 'LT' }),
  bank('C24', { aliases: ['C24 Bank', 'Check24'] }),
  bank('Consorsbank', { logo: 'consorsbank', aliases: ['Cortal Consors'] }),
  bank('HypoVereinsbank', { aliases: ['HVB', 'UniCredit'] }),
  bank('Santander'),
  bank('Targobank'),
  bank('norisbank'),
  bank('1822direkt'),
  bank('Sparda-Bank', { aliases: ['Sparda'] }),
  bank('PSD Bank', { aliases: ['PSD'] }),
  bank('GLS Bank', { aliases: ['GLS'] }),
  bank('Andere Bank'),
];

/** Vorlagen für Konten ohne bekannten Anbieter, je Art eine. */
export const GENERIC: Provider[] = [
  exchange({ name: '', label: 'Andere Börse', platform: '', identifierHint: 'Die Kunden-ID steht meist im Profil oder in den Kontoeinstellungen der Börse.' }),
  broker({ name: '', label: 'Anderer Broker', platform: '' }),
  wallet({ name: '', label: 'Wallet', platform: 'Wallet' }),
  bank('', { label: 'Andere Bank', platform: '' }),
];
