/** Typen der API (siehe /openapi/v1.json); Enums kommen als Zeichenketten. */

export type AccountType = 'Exchange' | 'Wallet' | 'Broker' | 'Bank';

/** Bankkonten zeigen nur Guthaben und Umsätze; Buchungen für die Steuer gibt es dort nie. */
export const keepsBookings = (a: { type: AccountType }): boolean => a.type !== 'Bank';

export interface Account {
  id: string;
  name: string;
  type: AccountType;
  platform: string;
  country: string | null;
  subAccount: string | null;
  /** Kunden-ID, Depotnummer oder Wallet-Adresse fürs Kontenverzeichnis. */
  identifier?: string | null;
}

export interface CreateAccountRequest {
  name: string;
  type: AccountType;
  platform: string;
  country?: string | null;
  subAccount?: string | null;
  identifier?: string | null;
}

/** Stammdaten ändern; fehlende Felder bleiben unverändert, leere Zeichenkette leert das Feld. */
export interface UpdateAccountRequest {
  name?: string;
  type?: AccountType;
  country?: string;
  subAccount?: string;
  identifier?: string;
}

export interface ImportError {
  lineNumber: number | null;
  reason: string;
}

export interface ImportReport {
  rowsRead: number;
  new: number;
  duplicates: number;
  needsReview: number;
  errors: ImportError[];
  unknownTypes: string[];
  warnings: string[];
  periodFromUtc?: string | null;
  periodToUtc?: string | null;
  periodComplete?: boolean;
}

export interface ImportRun {
  id: string;
  source: string;
  fileName: string;
  accountId: string;
  status: 'Preview' | 'Committed' | string;
  createdAtUtc: string;
  committedAtUtc: string | null;
  report: ImportReport;
}

export interface Finding {
  kind: string;
  message: string;
  transactionId: string | null;
  assetId: string | null;
  accountId: string | null;
  taxYear: number | null;
}

export interface Section23 {
  proceedsEur: number;
  costEur: number;
  feesEur: number;
  gainsEur: number;
  lossesEur: number;
  netEur: number;
  freigrenzeEur: number;
  belowFreigrenze: boolean;
  lossCarryInEur: number;
  lossUsedEur: number;
  taxableEur: number;
  lossCarryOutEur: number;
  taxFreeAfterPeriodNetEur: number;
}

export interface Section22 {
  incomeEur: number;
  expensesEur: number;
  netEur: number;
  freigrenzeEur: number;
  belowFreigrenze: boolean;
  taxableEur: number;
}

export interface Futures {
  realizedGainsEur: number;
  realizedLossesEur: number;
  fundingNetEur: number;
  tradingFeesEur: number;
  liquidationEur: number;
  netEur: number;
  records: number;
}

export interface YearSummary {
  year: number;
  lawRuleSet: string;
  lawVersion: string;
  section23: Section23;
  section22: Section22;
  futures: Futures;
  openFindings: Finding[];
}

export interface TaxRunRequest {
  year: number;
  applyReform2027?: boolean;
  method?: 'Fifo' | 'Average';
  otherPrivateSalesGainEur?: number;
  lossCarryForwardInEur?: number;
  section22ExpensesEur?: number;
  /** Nur diese Konten (Steuerprofil); fehlt = alle. */
  accountIds?: string[];
}

export interface FilingResult {
  summary: YearSummary;
  counts: TaxRunResult['counts'];
  byAccount: AccountBreakdown[];
  findings: number;
  isDraft: boolean;
}

export interface FilingListItem {
  id: string;
  year: number;
  label: string | null;
  taxpayerName: string | null;
  createdAtUtc: string;
  isDraft: boolean;
  findings: number;
  section23NetEur: number;
  section23TaxableEur: number;
  section22TaxableEur: number;
  futuresNetEur: number;
  accounts: number;
  dataChanged: boolean;
}

/** Eine Jahressumme, wie sie Börsen melden; `valueEur` fehlt ohne bekannten Kurs. */
export interface ReportedRow {
  accountId: string;
  account: string;
  asset: string;
  kind: string;
  label: string;
  count: number;
  quantity: number;
  valueEur: number | null;
}

export interface FilingDetail {
  id: string;
  year: number;
  label: string | null;
  taxpayerName: string | null;
  createdAtUtc: string;
  request: TaxRunRequest;
  ruleSet: string;
  inputHash: string;
  dataChanged: boolean;
  result: FilingResult;
}

export interface TaxRunResult {
  id: string;
  year: number;
  createdAtUtc: string;
  ruleSet: string;
  inputHash: string;
  inputUnchanged: boolean;
  counts: { lots: number; disposals: number; incomes: number; futuresRecords: number; transfers: number; findings: number; transactions: number };
  summary: YearSummary;
  findings: Finding[];
  diffToPrevious: { path: string; before: string | null; after: string | null }[] | null;
  isDraft: boolean;
  byAccount: AccountBreakdown[];
  /** Buchungen ohne Krypto-Bezug (Wertpapiere, Dividenden, Zinsen, Euro-Bewegungen); nicht Teil der Berechnung. */
  nonCrypto?: NonCryptoRow[] | null;
}

export interface NonCryptoRow {
  accountId: string;
  account: string;
  category: string;
  count: number;
  eurInEur: number;
  eurOutEur: number;
}

/** Ein Vorjahr in der Fortschreibung des Verlustvortrags (§ 23). */
export interface LossCarryYear {
  year: number;
  carryInEur: number;
  fromFiling: boolean;
  cryptoNetEur: number;
  otherPrivateSalesEur: number;
  totalGainEur: number;
  belowFreigrenze: boolean;
  usedEur: number;
  carryOutEur: number;
  openFindings: number;
}

/** Aus den Daten berechneter Verlustvortrag zu Beginn des Jahres. */
export interface LossCarryResult {
  year: number;
  carryInEur: number;
  firstDataYear: number | null;
  years: LossCarryYear[];
  openFindings: number;
}

export interface AccountBreakdown {
  accountId: string;
  account: string;
  disposals: number;
  section23NetEur: number;
  incomes: number;
  incomeEur: number;
  futuresRecords: number;
  futuresNetEur: number;
}

export interface DisposalRow {
  asset: string;
  account: string;
  quantity: number;
  acquired: string;
  disposed: string;
  holdingDays: number;
  costEur: number;
  proceedsEur: number;
  feeEur: number;
  gainEur: number;
  taxable: boolean;
  treatment: string;
  priceSource: string;
  transactionId: string;
}

export interface DisposalReport {
  year: number;
  rows: DisposalRow[];
  taxableGainEur: number;
  taxableLossEur: number;
  taxableNetEur: number;
  taxFreeNetEur: number;
}

export interface ReviewItem {
  id: string;
  kind: string;
  message: string;
  transactionId: string | null;
  assetId: string | null;
  accountId: string | null;
  taxYear: number | null;
  actions: string[];
  /** Coin, Menge, Zeitpunkt und Konto der betroffenen Buchung, soweit bekannt. */
  symbol?: string | null;
  quantity?: number | null;
  atUtc?: string | null;
  account?: string | null;
  /** Nur bei einem Anfangsbestand: Wert zum Kurs des ersten bekannten Tags. */
  estimateEur?: number | null;
  /** Alle Stellen eines zusammengefassten Hinweises, älteste zuerst. */
  spans?: { fromUtc: string | null; untilUtc: string; quantity: number }[] | null;
}

/** Eine Bewegung in der Spur eines Coins; `known` ist der Bestand, mit dem die Berechnung danach arbeitet. */
export interface TrailEntry {
  atUtc: string;
  what: string;
  change: number;
  known: number;
  atSource: number | null;
  state: 'Counted' | 'Open' | 'Internal' | 'Reviewed';
}

export interface TrailClue {
  kind: 'BeforeExport' | 'Inflow' | 'Deposit' | 'Booking' | 'OtherAccountOut' | 'OtherAccountHeld';
  atUtc: string;
  quantity: number;
  text: string;
  /** Die Menge passt zur fehlenden. */
  fits: boolean;
}

/** Weg eines Coins bis zu einem Abgang, für den Coins fehlen. */
export interface CoinTrail {
  symbol: string;
  account: string;
  platform: string;
  atUtc: string;
  needed: number;
  known: number;
  missing: number;
  /** Bestand laut Datei unmittelbar vor dem Abgang. */
  sourceBefore: number | null;
  clues: TrailClue[];
  entries: TrailEntry[];
}

export interface DecisionView {
  transactionId: string;
  kind: 'TransferToOwnAccount' | 'Acknowledged';
  targetAccountId: string | null;
  note: string | null;
  createdAtUtc: string;
}

export interface ReviewList {
  open: ReviewItem[];
  decisions: DecisionView[];
  openings: Opening[];
}

/** Coins ohne Kauf in den Daten (schon vor dem Export da oder später ohne Buchung dazugekommen) und womit die App sie ansetzt. */
export interface Opening {
  accountId: string;
  account: string;
  assetId: string;
  symbol: string;
  quantity: number;
  heldAtUtc: string;
  acquiredAtUtc: string;
  costEur: number;
  /** Automatic: Stablecoin zum EZB-Kurs; Estimated: Kurs des ersten bekannten Tags übernommen; Stated: eigene Angabe. */
  basis: 'Automatic' | 'Estimated' | 'Stated';
  priceSource: string | null;
  origin: 'BeforeExport' | 'MissingRows' | 'OtherArea' | 'ReviewedBooking' | 'Unexplained' | 'FuturesWallet' | 'FuturesLost';
}

export interface OpeningAnswer {
  acquiredOn?: string;
  costEur?: number;
}

export interface PriceFillResult {
  added: number;
  /** Welche Quellen nicht erreichbar waren. */
  problem: string | null;
}

export interface EcbImportResult {
  rates: number;
  assets: string[];
  pricesStored: number;
  warning: string | null;
}

export interface Holding {
  accountId: string;
  account: string;
  asset: string;
  quantity: number;
  costEur: number;
  lots: number;
  oldestAcquired: string;
  nextTaxFreeFrom: string;
  /** Teil der Menge, dessen Haltefrist schon vorbei ist. */
  taxFreeQuantity: number;
  /** Ab diesem Tag ist alles steuerfrei. */
  allTaxFreeFrom: string;
  /** Zu diesem Coin sind Punkte ungeklärt: Menge und Kaufpreis können noch falsch sein. */
  open: boolean;
  /** Was genau offen ist, in welchem Jahr und bei welchem Coin man es klärt: Fehlt bei einem Tausch der Kurs des einen, wartet auch der andere. */
  gap?: { kind: string; year: number | null; asset: string } | null;
  /** Menge laut Buchungen, wenn die Börse eine andere nennt; `quantity` ist dann die der Börse. */
  booked?: number | null;
  /** Teil der Menge, der als Sicherheit in offenen Futures steckt. */
  inFutures?: number;
}

export interface ConnectionStatus {
  configured: boolean;
  accountType: string | null;
  warnings: string[];
  lastSyncAtUtc: string | null;
  lastSyncSummary: string | null;
  /** Angaben, die diese Börse beim Verbinden braucht. */
  fields: KeyField[];
}

/** `lines`: mehrzeilig, z. B. ein privater Schlüssel. */
export interface KeyField { name: string; label: string; secret: boolean; lines: boolean }

/** Börsen, die sich über eine API abrufen lassen. */
export type ApiProviderKey = 'bitget' | 'bitvavo' | 'bybit' | 'kraken' | 'kraken-futures' | 'coinbase';

/** Verbindung zu Trade Republic über die gesetzliche Kontoschnittstelle. */
export interface BankStatus {
  configured: boolean;
  /** Der Schlüssel ist gespeichert, die Anmeldung bei der Bank steht noch aus. */
  waiting: boolean;
  validUntil: string | null;
  lastSyncAtUtc: string | null;
  error: string | null;
  /** Bewegungen, die jünger sind als die letzte Buchung in der App. */
  newerCount: number;
  newestOn: string | null;
  /** Bank, bei der die Freigabe gilt. */
  bank?: string | null;
  /** Der Schlüssel für Enable Banking liegt schon vor, von diesem oder einem anderen Konto. */
  keyKnown?: boolean;
  /** Vorher fragt die App die Bank nicht; fehlt, wenn der nächste Abruf schon fällig ist. */
  nextFetchAtUtc?: string | null;
  /** Die letzte Anmeldung gelang, aber bei Enable Banking fehlt die Freigabe für dieses Konto. */
  unlinked?: boolean;
  /** Der Browser kommt über die App selbst zurück und warnt dabei beim ersten Mal. */
  ownReturn?: boolean;
}

/**
 * `url`: Anmeldeseite; fehlt sie, passt der Name auf mehrere oder keine Bank und `banks` nennt die Auswahl.
 * `returns`: Nach der Anmeldung führt der Browser von selbst in die App zurück.
 */
export interface BankStart { url: string | null; banks: string[]; returns?: boolean }

/** Womit die Rückkehr von der Bank endete. */
export interface BankReturn { accountId: string; bank: string; outcome: 'Connected' | 'Unlinked' | 'Cancelled' | 'Failed'; message: string | null }

export interface BankMove { day: string; amount: number; currency: string; name: string | null; purpose: string | null; kind: string | null }

/** Scalable Capital: Den Stand bringt ein Skript auf dem Rechner. */
export interface ScalableStatus {
  configured: boolean;
  lastSyncAtUtc: string | null;
  /** Von wann der Stand ist, der gerade gilt; bei einer Störung älter als der letzte Abruf. */
  standingAtUtc: string | null;
  error: string | null;
  /** Käufe und Verkäufe, die jünger sind als die letzte Buchung in der App. */
  newerCount: number;
  newestOn: string | null;
}

export interface WalletEntry {
  network: 'Bitcoin' | 'Ethereum' | 'Solana';
  address: string;
  /** Öffentlicher Kontoschlüssel (xpub) statt einer einzelnen Adresse. */
  isKey: boolean;
  balances: Record<string, number>;
  /** Token, die die App nicht kennt; sie zählen nicht mit. */
  unknown: number;
  warning: string | null;
}

/** Eigene Wallet über öffentliche Adressen; `differences` vergleicht mit den Buchungen und ändert nichts. */
export interface WalletStatus {
  configured: boolean;
  addresses: WalletEntry[];
  lastSyncAtUtc: string | null;
  standingAtUtc: string | null;
  error: string | null;
  differences: BalanceMismatch[];
}

/** Stand einer angebundenen Börse; `error` nennt den Grund, wenn der letzte Abruf gescheitert ist. */
export interface Connection {
  accountId: string;
  account: string;
  provider: string;
  providerName: string;
  running: boolean;
  lastSyncAtUtc: string | null;
  error: string | null;
  newTransactions: number | null;
  /** Von wann der Kontostand ist; fehlt, solange noch keiner geladen ist. */
  balanceAtUtc?: string | null;
  /** Der Abruf bringt auch die Buchungen; sonst nur den Stand, und die Buchungen kommen weiter aus dem Export. */
  bookings: boolean;
  /** Der Kontostand kommt laufend, nicht nur beim Abruf. */
  live: boolean;
}

/** Ein Abruf im Protokoll; gleiche Ergebnisse nacheinander stehen als eine Zeile mit `count`. */
export interface SyncRunView { startedAtUtc: string; lastAtUtc: string; count: number; new: number; duplicates: number; errors: number; problem: string | null }

export interface Connections {
  running: boolean;
  accounts: Connection[];
}

export interface BalanceItem {
  asset: string;
  amount: number;
  eurPrice: number | null;
  eurValue: number | null;
}

/** Kontostand direkt von der Börse; `totalEur` enthält nur Coins mit bekanntem Kurs. */
export interface AccountBalance {
  accountId: string;
  atUtc: string;
  error: string | null;
  items: BalanceItem[];
  totalEur: number | null;
  withoutPrice: string[];
  /** Nur das Geld auf dem Verrechnungskonto; Coins und Wertpapiere daneben nennt die Schnittstelle nicht. */
  onlyCash?: boolean;
  /** Wertpapiere im Depot, wenn der Anbieter sie nennt; nicht in `totalEur`. */
  papers?: { isin: string; name: string; quantity: number }[] | null;
  /** Gewinn oder Verlust offener Futures je Coin, nicht in `totalEur`. */
  openResults?: BalanceItem[];
}

export interface Balances {
  pricesAtUtc: string | null;
  eurPrices: Record<string, number>;
  accounts: AccountBalance[];
}

export interface BalanceMismatch {
  symbol: string;
  exchangeBalance: number;
  computedHolding: number;
  difference: number;
}

export interface ExchangeSyncResult {
  import: ImportReport;
  failedSections: string[];
  warnings: string[];
  balanceMismatches: BalanceMismatch[];
  balanceCheckSkipped: string | null;
}

export interface ManualPrice {
  assetId: string;
  at: string;
  eurPrice: number;
  source: string;
}

export interface ImportListItem {
  id: string;
  source: string;
  fileName: string;
  accountId: string;
  account: string;
  status: 'Pending' | 'Committed' | string;
  createdAtUtc: string;
  new: number | null;
}

export interface Overview {
  accounts: number;
  transactions: number;
  years: number[];
  imports: ImportListItem[];
  prices: number;
  ecbRatesUntil: string | null;
  openFindings: number;
  missingPrices: number;
  findingsByKind: Record<string, number>;
  accountStats: AccountStats[];
}

export interface AccountStats {
  id: string;
  name: string;
  platform: string;
  type: AccountType;
  transactions: number;
  years: number[];
  imports: number;
  lastImportAtUtc: string | null;
  identifier?: string | null;
}

/** Ergebnis einer Datei im Sammel-Upload (mehrere Dateien, Ordner, ZIP). */
export interface BatchFileResult {
  fileName: string;
  source: string | null;
  accountId: string | null;
  account: string | null;
  accountCreated: boolean;
  run: ImportRun | null;
  skipped: string | null;
  error: string | null;
}

export type LedgerState = 'Empty' | 'Complete' | 'Warning' | 'Gap';

export interface LedgerFile {
  importRunId: string;
  fileName: string;
  source: string;
  committedAtUtc: string;
  newTransactions: number;
  fromUtc: string | null;
  toUtc: string | null;
}

export interface LedgerApi {
  source: string;
  syncs: number;
  lastSyncAtUtc: string;
  firstFromUtc: string | null;
  coveredUntilUtc: string | null;
  /** `null`, wenn die API die ganze Historie liefert. */
  historyLimitDays: number | null;
}

/** Datenbestand eines Kontos: alle Buchungen aus Dateien und API-Abrufen, lückenlos bis, zuletzt aktualisiert. */
export interface AccountLedgerStatus {
  accountId: string;
  account: string;
  platform: string;
  identifier: string | null;
  transactionCount: number;
  firstTransactionUtc: string | null;
  lastTransactionUtc: string | null;
  lastUpdatedUtc: string | null;
  state: LedgerState;
  completeUntilUtc: string | null;
  basis: 'Api' | 'File' | null;
  gaps: { fromUtc: string; toUtc: string }[];
  nextSyncDeadlineUtc: string | null;
  hints: string[];
  files: LedgerFile[];
  api: LedgerApi | null;
  /** Gesetzt, wenn Buchungen vor diesem Zeitpunkt fehlen (die früheste Datei beginnt mit vorhandenem Bestand). */
  historyMissingBeforeUtc?: string | null;
  /** Wann zuletzt feststand, dass es keine neuen Buchungen gibt: Export ohne Neues oder eigene Angabe. */
  checkedAtUtc?: string | null;
}

export interface BatchCommitResult {
  committed: ImportRun[];
  /** Dateien ohne neue Buchungen; sie werden nicht gespeichert. */
  unchanged: string[];
}

// ---- Steuererklärung ----

export type TaxProfileKind = 'Person' | 'Company';

/** Stammdaten eines Steuerprofils; in der Datenbank nur verschlüsselt. */
export interface ProfileData {
  firstName?: string | null;
  lastName?: string | null;
  birthDate?: string | null;
  occupation?: string | null;
  taxId?: string | null;
  taxNumber?: string | null;
  taxOffice?: string | null;
  street?: string | null;
  houseNumber?: string | null;
  postalCode?: string | null;
  city?: string | null;
  state?: string | null;
  religion?: string | null;
  maritalStatus?: string | null;
  marriedSince?: string | null;
  /** Steuerprofil der anderen Person; der Server trägt es in beiden Profilen ein. */
  partnerId?: string | null;
  /** Spalte im Vordruck: A oder B; leer heißt nach Alphabet. */
  formColumn?: string | null;
  iban?: string | null;
  companyName?: string | null;
  legalForm?: string | null;
  vatId?: string | null;
  businessId?: string | null;
}

export interface SaveProfileRequest {
  kind: TaxProfileKind;
  data: ProfileData;
  displayName?: string | null;
  accountIds?: string[] | null;
}

export interface ProfileDetail {
  id: string;
  kind: TaxProfileKind;
  displayName: string;
  data: ProfileData;
  accountIds: string[];
}

export interface ProfileAccount {
  id: string;
  name: string;
  platform: string;
}

export interface ReturnListItem {
  id: string;
  year: number;
  updatedAtUtc: string;
  submittedAtUtc: string | null;
  /** Anteil der beantworteten Fragen in Prozent; null, solange niemand damit begonnen hat. */
  progress?: number | null;
  /** Laut Steuerbescheid, sonst wie abgegeben; fehlt, solange nichts abgegeben ist. */
  refund?: number | null;
  /** Der Steuerbescheid ist eingetragen. */
  assessed?: boolean;
  /** Gilt für ein Paar gemeinsam. */
  joint?: boolean;
}

/** Beleg zu einer Frage; „notice“ ist der Steuerbescheid. */
export interface Receipt {
  id: string;
  question: string;
  fileName: string;
  uploadedAtUtc: string;
}

/** Abgeschriebene Zahlen des Steuerbescheids; fehlend = nicht eingetragen. */
export interface AssessmentNotice {
  issuedOn?: string | null;
  taxableIncome?: number | null;
  incomeTax?: number | null;
  solidarity?: number | null;
  churchTax?: number | null;
  /** Erstattung positiv, Nachzahlung negativ. */
  result?: number | null;
}

export interface NoticeView {
  notice: AssessmentNotice;
  rows: { label: string; own: number | null; notice: number; difference: number | null }[];
  /** null: Es gibt keine eigene Rechnung zum Vergleichen. */
  matches: boolean | null;
  objection: { received: string; until: string; passed: boolean } | null;
}

export interface ProfileCard {
  id: string;
  kind: TaxProfileKind;
  displayName: string;
  /** false: Der Schlüsselring fehlt, die Stammdaten sind nicht lesbar. */
  readable: boolean;
  maskedTaxId: string | null;
  maskedTaxNumber: string | null;
  taxOffice: string | null;
  legalForm: string | null;
  missing: string[];
  accounts: ProfileAccount[];
  returns: ReturnListItem[];
}

export interface ProfileOverview {
  profiles: ProfileCard[];
  unassignedAccounts: ProfileAccount[];
  years: number[];
}

export type ReturnArea = 'CryptoSpot' | 'CryptoIncome' | 'Futures' | 'Securities' | 'Employment' | 'Expenses';

/** Angaben in Euro; fehlend = nicht angegeben. */
/** Einnahmen ohne eigenen Bereich. Bis auf den Minijob gehören sie in die Steuererklärung, die App rechnet sie aber nicht. */
export type OtherIncomeKind = 'Minijob' | 'Pension' | 'Freelance' | 'Business' | 'Rental' | 'Farming';
/** Antwort auf eine der geführten Fragen: „later“ ist für später vorgemerkt, „carried“ kommt aus dem Vorjahr und ist noch zu bestätigen. */
export type Answer = 'yes' | 'no' | 'done' | 'later' | 'carried';

/** Spouse = der eigene Ehepartner, Elsewhere = jemand anderes, None = verstorben oder nicht feststellbar. */
export type OtherParent = 'Spouse' | 'Elsewhere' | 'None';
export type DisabilityMark = 'None' | 'Walking' | 'SevereWalking' | 'Helpless';

export interface ReturnChild {
  name?: string | null;
  birthDate?: string | null;
  taxId?: string | null;
  otherParent: OtherParent;
  /** Volljährig: Monate in Schule, Ausbildung oder Studium. */
  trainingMonths?: number | null;
  awayMonths?: number | null;
  childcare?: number | null;
  schoolFees?: number | null;
  disabilityGrade?: number | null;
  disabilityMark?: DisabilityMark | null;
}

export interface ReturnInputs {
  /** Antworten je Frage; sie steuern nur, was noch gefragt wird. */
  answers?: Record<string, Answer> | null;
  /** Anteil der beantworteten Fragen in Prozent. */
  progress?: number | null;
  otherIncomeKinds?: OtherIncomeKind[] | null;
  grossWage?: number | null;
  wageTax?: number | null;
  wageSoli?: number | null;
  wageChurchTax?: number | null;
  pensionEmployee?: number | null;
  healthEmployee?: number | null;
  careEmployee?: number | null;
  unemploymentEmployee?: number | null;
  pensionEmployer?: number | null;
  wageReplacement?: number | null;
  commuteTaxFree?: number | null;
  commuteFlatTaxed?: number | null;
  healthSubsidy?: number | null;
  careSubsidy?: number | null;
  /** Monate ohne Arbeitslohn (1 bis 12); für sie fehlt keine Abrechnung. */
  monthsWithoutJob?: number[] | null;
  commuteKilometres?: number | null;
  commuteDays?: number | null;
  commuteByCar?: boolean;
  homeOfficeDays?: number | null;
  workEquipment?: number | null;
  training?: number | null;
  unionFees?: number | null;
  otherWorkExpenses?: number | null;
  homeStudy?: number | null;
  travelCosts?: number | null;
  /** Vermögenswirksame Leistungen: Antrag auf die Arbeitnehmer-Sparzulage. */
  savingsBonus?: boolean | null;
  transferPayments?: number | null;
  pensionGross?: number | null;
  pensionIncrease?: number | null;
  pensionStartYear?: number | null;
  healthSelf?: number | null;
  careSelf?: number | null;
  healthSelfSubsidy?: number | null;
  privateHealth?: number | null;
  privateCare?: number | null;
  privateSubsidy?: number | null;
  healthExtra?: number | null;
  liabilityInsurance?: number | null;
  disabilityInsurance?: number | null;
  basicPension?: number | null;
  children?: ReturnChild[] | null;
  singleParent?: boolean | null;
  disabilityGrade?: number | null;
  disabilityMark?: DisabilityMark | null;
  careGrade?: number | null;
  careCosts?: number | null;
  funeralCosts?: number | null;
  otherBurdens?: number | null;
  craftsmenLabour?: number | null;
  householdServices?: number | null;
  donations?: number | null;
  medicalCosts?: number | null;
  medicalReimbursed?: number | null;
  churchTaxPaid?: number | null;
  churchTaxRefunded?: number | null;
  domesticIncome?: number | null;
  domesticStockGains?: number | null;
  domesticLossesOther?: number | null;
  domesticLossesStocks?: number | null;
  allowanceUsed?: number | null;
  allowanceUsedElsewhere?: number | null;
  withheldTax?: number | null;
  withheldSoli?: number | null;
  withheldChurchTax?: number | null;
  creditedForeignTax?: number | null;
  creditableForeignTax?: number | null;
  foreignIncome?: number | null;
  foreignStockGains?: number | null;
  foreignStockLosses?: number | null;
  foreignFundDistributions?: number | null;
  foreignFundGains?: number | null;
  assessedLossCarry?: number | null;
  otherPrivateSales?: number | null;
  section22Expenses?: number | null;
}

export interface AreaInfo {
  area: ReturnArea;
  selected: boolean;
  hasData: boolean;
  summary: string;
}

export interface ReturnCheck {
  severity: 'Error' | 'Warning' | 'Info';
  text: string;
  target: 'profile' | 'partner' | 'inputs' | 'areas' | 'data' | 'accounts' | 'securities' | null;
  /** Kennung der Frage, die den Punkt klärt. */
  question?: string | null;
}

export interface ReturnBenefit {
  title: string;
  text: string;
  legalBasis: string;
  effectEur: number | null;
  /** Kennung einer noch offenen Frage, an der die Aussage hängt. */
  question?: string | null;
}

export interface ElsterLine {
  line: string | null;
  label: string;
  value: string;
  copy: string;
  hint: string | null;
}

export interface ElsterForm {
  name: string;
  title: string;
  lines: ElsterLine[];
  note: string | null;
  /** Als übertragen abgehakt. */
  done?: boolean;
  /** War abgehakt, seitdem haben sich Werte geändert. */
  changed?: boolean;
}

export interface IncomeTaxEstimate {
  taxableIncome: number;
  incomeTax: number;
  capitalTax: number;
  solidarity: number;
  churchTax: number;
  withheld: number;
  /** Positiv = Erstattung, negativ = Nachzahlung. */
  refund: number;
  /** 2 = gemeinsames Ergebnis eines Paares. */
  persons: number;
  /** Freibeträge der Kinder, bei denen sie mehr bringen als das Kindergeld. */
  childAllowances?: number;
  /** Kindergeld, das dafür in der Einkommensteuer angerechnet ist. */
  childBenefit?: number;
  /** Was von Haftpflicht und anderen Versicherungen noch zählen würde. */
  provisionsRoom?: number;
}

/** Die andere Person eines Paares und der Vergleich beider Wege. */
export interface CoupleView {
  partnerProfileId: string;
  partnerName: string;
  /** null, solange es für das Jahr keine Angaben gibt. */
  partnerReturnId: string | null;
  separate: boolean;
  joint: IncomeTaxEstimate | null;
  ownRefund: number | null;
  partnerRefund: number | null;
  partnerOpen: number;
}

export type WageField =
  | 'GrossWage' | 'WageTax' | 'WageSoli' | 'WageChurchTax' | 'PensionEmployee' | 'HealthEmployee' | 'CareEmployee' | 'UnemploymentEmployee'
  | 'PensionEmployer' | 'WageReplacement' | 'CommuteTaxFree' | 'CommuteFlatTaxed' | 'HealthSubsidy' | 'CareSubsidy';
export type WageFigures = Partial<Record<WageField, number>>;
export type WageDocumentKind = 'Payslip' | 'Certificate';
export type WageMonthState = 'Certificate' | 'Payslip' | 'Included' | 'NoJob' | 'Later' | 'Missing';

/** Eine Monatsabrechnung oder Lohnsteuerbescheinigung. Fehlt ein Betrag, wurde er nicht erkannt. */
export interface WageEntry {
  kind: WageDocumentKind;
  year: number;
  fromMonth: number;
  toMonth: number;
  figures: WageFigures;
  /** Jahreswerte bis einschließlich dieses Monats. */
  yearFigures: WageFigures | null;
  notes: string[];
  needsReview: boolean;
  /** Aus einem Foto oder Scan gelesen. */
  scanned?: boolean;
  corrected: boolean;
}

export type WageEntryEdit = Pick<WageEntry, 'kind' | 'year' | 'fromMonth' | 'toMonth' | 'figures' | 'yearFigures'>;

export interface WageDocument {
  id: string;
  fileName: string;
  uploadedAtUtc: string;
  entries: WageEntry[];
  /** Geht in die Summen ein; sonst decken andere Belege den Zeitraum ab. */
  used: boolean;
}

/** Lohnbelege eines Jahres und ihre Summen. */
export interface WageView {
  months: { month: number; state: WageMonthState }[];
  missing: number[];
  values: WageFigures;
  unrecognised: WageField[];
  source: string | null;
  parallelJobs: boolean;
  notes: string[];
  documents: WageDocument[];
}

export interface WageUploadResult {
  files: { fileName: string; status: 'Added' | 'Duplicate' | 'NotRead' | 'PasswordNeeded' | 'Rejected'; text: string }[];
  /** Im Steuerprofil ergänzte Angaben. */
  profile: string[];
}

export interface TaxReturnView {
  id: string;
  profileId: string;
  profileName: string;
  year: number;
  areas: AreaInfo[];
  inputs: ReturnInputs;
  checks: ReturnCheck[];
  estimate: IncomeTaxEstimate | null;
  estimateNote: string | null;
  benefits: ReturnBenefit[];
  ideas: string[];
  forms: ElsterForm[];
  linesVerified: boolean;
  wages: WageView;
  deadline: { mandatory: string; voluntary: string; likelyMandatory: boolean; mandatoryPassed: boolean; reason: string };
  filingId: string | null;
  submittedAtUtc: string | null;
  updatedAtUtc: string;
  /** Fehlt ohne verbundenes Profil der anderen Person. */
  couple?: CoupleView | null;
  /** Kosten für den Job im Vergleich zum Pauschbetrag; fehlt ohne Job. */
  work?: { total: number; allowance: number } | null;
  notice?: NoticeView | null;
  /** Seit der Abgabe wurden Angaben geändert, die das Ergebnis verschieben. */
  changedSinceSubmission?: boolean;
  /** Ob die App selbst absenden darf; `reason` nennt, was fehlt. */
  direct?: { available: boolean; reason: string | null; receipt: { sentAtUtc: string; ticket: string } | null } | null;
}

export type Permission = 'Yes' | 'Unclear' | 'No';

/** Was eine Datenquelle erlaubt; `basis` sagt, worauf die Einordnung beruht. */
export interface Licence {
  readonly id: string;
  readonly name: string;
  readonly data: string;
  readonly public: Permission;
  readonly commercial: Permission;
  readonly reason: string;
  readonly terms: string | null;
  readonly credit: string | null;
  readonly basis: 'Read' | 'Excerpt' | 'Open';
  readonly shown: boolean;
}

export interface LicenceView {
  readonly use: 'Private' | 'Public' | 'Commercial';
  readonly sources: readonly Licence[];
}
