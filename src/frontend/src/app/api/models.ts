/** Typen der API (siehe /openapi/v1.json); Enums kommen als Zeichenketten. */

export type AccountType = 'Exchange' | 'Wallet' | 'Broker';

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
}

export interface BitgetStatus {
  configured: boolean;
  accountType: string | null;
  warnings: string[];
  lastSyncAtUtc: string | null;
  lastSyncSummary: string | null;
}

export interface BalanceMismatch {
  symbol: string;
  exchangeBalance: number;
  computedHolding: number;
  difference: number;
}

export interface BitgetSyncResult {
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
  historyLimitDays: number;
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
}

export interface BatchCommitResult {
  committed: ImportRun[];
  /** Dateien ohne neue Buchungen; sie werden nicht gespeichert. */
  unchanged: string[];
}
