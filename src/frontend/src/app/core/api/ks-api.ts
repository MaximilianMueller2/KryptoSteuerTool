import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CoinTrail,
  Account,
  AccountLedgerStatus,
  BatchCommitResult,
  BatchFileResult,
  ApiProviderKey, BankMove, BankReturn, BankStart, BankStatus, LicenceView, ScalableStatus, WalletStatus,
  Balances,
  Connections,
  SyncRunView,
  ConnectionStatus,
  CreateAccountRequest,
  DecisionView,
  DisposalReport,
  EcbImportResult,
  ExchangeSyncResult,
  FilingDetail,
  ReportedRow,
  FilingListItem,
  Holding,
  OpeningAnswer,
  Overview,
  PriceFillResult,
  ManualPrice,
  ProfileDetail,
  ProfileOverview,
  ReturnArea,
  ReturnInputs,
  SaveProfileRequest,
  TaxReturnView, WageEntryEdit, WageUploadResult,
  LossCarryResult,
  ReviewList,
  TaxRunRequest,
  TaxRunResult,
  UpdateAccountRequest, AssessmentNotice, Receipt,
} from './models';

/** Liest die Fehlermeldung einer Problem-Antwort der API (`detail`) oder fällt auf einen Standardtext zurück. */
export function errorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    if (detail) return detail;
    if (error.status === 0) return 'API nicht erreichbar.';
  }
  return 'Die Anfrage ist fehlgeschlagen.';
}

/** Zugriff auf die Backend-API (handgeschrieben, bis der Client aus der OpenAPI-Spezifikation generiert wird). */
@Injectable({ providedIn: 'root' })
export class KsApi {
  private readonly http = inject(HttpClient);

  overview(): Observable<Overview> {
    return this.http.get<Overview>('/api/overview');
  }

  listAccounts(): Observable<Account[]> {
    return this.http.get<Account[]>('/api/accounts');
  }

  createAccount(request: CreateAccountRequest): Observable<Account> {
    return this.http.post<Account>('/api/accounts', request);
  }

  /** Ändert Land oder Kennung; nicht übergebene Felder bleiben unverändert. */
  updateAccount(id: string, changes: UpdateAccountRequest): Observable<Account> {
    return this.http.patch<Account>(`/api/accounts/${id}`, changes);
  }

  deleteAccount(id: string): Observable<void> {
    return this.http.delete<void>(`/api/accounts/${id}`);
  }

  /** Verlustvortrag zu Beginn des Jahres aus den Vorjahren der importierten Daten. */
  lossCarry(request: TaxRunRequest): Observable<LossCarryResult> {
    return this.http.post<LossCarryResult>('/api/tax/loss-carry', request);
  }

  previewTax(request: TaxRunRequest): Observable<TaxRunResult> {
    return this.http.post<TaxRunResult>('/api/tax/preview', request);
  }

  saveFiling(request: TaxRunRequest, label: string | null, taxpayerName: string | null): Observable<FilingDetail> {
    return this.http.post<FilingDetail>('/api/tax/filings', { request, label, taxpayerName });
  }

  filings(): Observable<FilingListItem[]> {
    return this.http.get<FilingListItem[]>('/api/tax/filings');
  }

  filing(id: string): Observable<FilingDetail> {
    return this.http.get<FilingDetail>(`/api/tax/filings/${id}`);
  }

  deleteFiling(id: string): Observable<void> {
    return this.http.delete<void>(`/api/tax/filings/${id}`);
  }

  /** Jahressummen je Börse und Coin zum Vergleich mit den Meldungen der Anbieter (ab 2026). */
  filingReported(id: string): Observable<ReportedRow[]> {
    return this.http.get<ReportedRow[]>(`/api/tax/filings/${id}/reported`);
  }

  /** Download-Adresse eines Berichts; mit `accountId` nur der Nachweis dieses Kontos (je Börse ein Dokument). */
  filingReportUrl(id: string, format: 'pdf' | 'xlsx' | 'csv' | 'zip', accountId?: string): string {
    const base = `/api/tax/filings/${id}/${format}`;
    return accountId ? `${base}?account=${encodeURIComponent(accountId)}` : base;
  }

  /** Mehrere Dateien oder ZIP-Archive; Ordner-Uploads behalten ihren relativen Pfad als Dateinamen. Ohne Vorgaben erkennt die App alles selbst. */
  batchImport(files: UploadFile[], options: { accountId?: string; source?: string; timeZone?: string } = {}): Observable<BatchFileResult[]> {
    const form = new FormData();
    for (const f of files) form.append('files', f.file, f.path);
    for (const [key, value] of Object.entries(options)) if (value) form.append(key, value);
    return this.http.post<BatchFileResult[]>('/api/imports/batch', form);
  }

  commitBatch(runIds: string[]): Observable<BatchCommitResult> {
    return this.http.post<BatchCommitResult>('/api/imports/batch/commit', { runIds });
  }

  ledger(): Observable<AccountLedgerStatus[]> {
    return this.http.get<AccountLedgerStatus[]>('/api/ledger');
  }

  /** Bei diesem Konto gibt es gerade nichts Neues. */
  confirmUpToDate(accountId: string): Observable<void> {
    return this.http.post<void>(`/api/ledger/${accountId}/checked`, null);
  }

  /** Download-Adresse der fortlaufenden CSV eines Kontos. */
  ledgerCsvUrl(accountId: string): string {
    return `/api/ledger/${encodeURIComponent(accountId)}/csv`;
  }

  discardImport(id: string): Observable<void> {
    return this.http.delete<void>(`/api/imports/${id}`);
  }

  runTax(request: TaxRunRequest): Observable<TaxRunResult> {
    return this.http.post<TaxRunResult>('/api/tax/runs', request);
  }

  disposals(year: number, reform = false): Observable<DisposalReport> {
    return this.http.get<DisposalReport>(`/api/tax/years/${year}/disposals`, { params: { reform } });
  }

  /** Download-Adresse des Jahresberichts (`pdf`, `xlsx` oder `csv`); der Name erscheint auf dem Deckblatt. */
  reportUrl(year: number, format: 'pdf' | 'xlsx' | 'csv', name: string, reform: boolean): string {
    const query = new URLSearchParams({ reform: String(reform) });
    if (name.trim()) query.set('name', name.trim());
    return `/api/reports/${year}/${format}?${query.toString()}`;
  }

  holdings(): Observable<Holding[]> {
    return this.http.get<Holding[]>('/api/tax/holdings');
  }

  connectionStatus(accountId: string, provider: ApiProviderKey): Observable<ConnectionStatus> {
    return this.http.get<ConnectionStatus>(`/api/accounts/${accountId}/${provider}`);
  }

  saveCredentials(accountId: string, provider: ApiProviderKey, credentials: Record<string, string>): Observable<ConnectionStatus> {
    return this.http.put<ConnectionStatus>(`/api/accounts/${accountId}/${provider}`, credentials);
  }

  deleteCredentials(accountId: string, provider: ApiProviderKey | 'bank' | 'scalable' | 'wallet'): Observable<void> {
    return this.http.delete<void>(`/api/accounts/${accountId}/${provider}`);
  }

  syncAccount(accountId: string, provider: ApiProviderKey | 'bank' | 'wallet'): Observable<ExchangeSyncResult> {
    return this.http.post<ExchangeSyncResult>(`/api/accounts/${accountId}/${provider}/sync`, {});
  }

  bankStatus(accountId: string): Observable<BankStatus> {
    return this.http.get<BankStatus>(`/api/accounts/${accountId}/bank`);
  }

  scalableStatus(accountId: string): Observable<ScalableStatus> {
    return this.http.get<ScalableStatus>(`/api/accounts/${accountId}/scalable`);
  }

  walletStatus(accountId: string): Observable<WalletStatus> {
    return this.http.get<WalletStatus>(`/api/accounts/${accountId}/wallet`);
  }

  /** Alle Adressen dieses Kontos; was fehlt, fragt die App nicht mehr ab. */
  saveWallet(accountId: string, addresses: string[]): Observable<WalletStatus> {
    return this.http.put<WalletStatus>(`/api/accounts/${accountId}/wallet`, { addresses });
  }

  /** Nennt die Anmeldeseite der Bank oder die Banken zur Auswahl; ohne Schlüssel gilt der gespeicherte. */
  startBank(accountId: string, key?: { applicationId: string; privateKey: string }, bank?: string): Observable<BankStart> {
    return this.http.post<BankStart>(`/api/accounts/${accountId}/bank/start`, { ...key, ...(bank ? { bank } : {}) });
  }

  /** Die letzten Umsätze, neueste zuerst. */
  bankMoves(accountId: string): Observable<BankMove[]> {
    return this.http.get<BankMove[]>(`/api/accounts/${accountId}/bank/moves`);
  }

  confirmBank(accountId: string, address: string): Observable<BankStatus> {
    return this.http.post<BankStatus>(`/api/accounts/${accountId}/bank/confirm`, { address });
  }

  /** Was jede Datenquelle erlaubt. */
  licences(): Observable<LicenceView> {
    return this.http.get<LicenceView>('/api/licences');
  }

  cancelBank(accountId: string): Observable<void> {
    return this.http.delete<void>(`/api/accounts/${accountId}/bank/login`);
  }

  /** Rückkehr von der Bank; zu welchem Konto sie gehört, weiß der Server. */
  returnFromBank(address: string): Observable<BankReturn> {
    return this.http.post<BankReturn>('/api/bank/return', { address });
  }

  connections(): Observable<Connections> {
    return this.http.get<Connections>('/api/connections');
  }

  /** Startet den Abruf aller angebundenen Konten im Hintergrund; der Server lässt kürzlich abgerufene aus. */
  refreshConnections(): Observable<Connections> {
    return this.http.post<Connections>('/api/connections/refresh', {});
  }

  /** Prüft im Hintergrund alle Kontostände; ändert sich einer, holt der Server gleich die Buchungen dazu. */
  watchConnections(): Observable<Connections> {
    return this.http.post<Connections>('/api/connections/watch', {});
  }

  syncRuns(accountId: string): Observable<SyncRunView[]> {
    return this.http.get<SyncRunView[]>(`/api/connections/${accountId}/runs`);
  }

  balances(): Observable<Balances> {
    return this.http.get<Balances>('/api/connections/balances');
  }

  review(year?: number): Observable<ReviewList> {
    return this.http.get<ReviewList>('/api/review', year ? { params: { year } } : {});
  }

  coinTrail(transactionId: string, assetId: string): Observable<CoinTrail> {
    return this.http.get<CoinTrail>(`/api/review/trail/${transactionId}/${assetId}`);
  }

  decideOwnTransfer(transactionId: string, body: { targetAccountId?: string; newAccountName?: string; note?: string }): Observable<DecisionView> {
    return this.http.put<DecisionView>(`/api/review/transfers/${transactionId}/own-account`, body);
  }

  acknowledge(transactionId: string, note: string | null): Observable<DecisionView> {
    return this.http.put<DecisionView>(`/api/review/transactions/${transactionId}/acknowledge`, { note });
  }

  revoke(transactionId: string): Observable<void> {
    return this.http.delete<void>(`/api/review/decisions/${transactionId}`);
  }

  /** Kauf eines Anfangsbestands festlegen; ohne Angaben gilt der Kurs des ersten bekannten Tags. */
  decideOpening(accountId: string, assetId: string, heldAt: string, answer: OpeningAnswer): Observable<void> {
    return this.http.put<void>(`/api/review/openings/${accountId}/${assetId}`, answer, { params: { heldAt } });
  }

  revokeOpening(accountId: string, assetId: string, heldAt: string): Observable<void> {
    return this.http.delete<void>(`/api/review/openings/${accountId}/${assetId}`, { params: { heldAt } });
  }

  uploadEcb(file: File): Observable<EcbImportResult> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<EcbImportResult>('/api/prices/ecb', form);
  }

  setManualPrice(request: { symbol: string; at: string; eurPrice: number; source: string | null }): Observable<ManualPrice> {
    return this.http.put<ManualPrice>('/api/prices', request);
  }

  /** Ermittelt alle fehlenden Euro-Kurse selbst (EZB, danach die Kurshistorie der Börsen). */
  fillPrices(): Observable<PriceFillResult> {
    return this.http.post<PriceFillResult>('/api/prices/fill', {});
  }

  // ---- Steuererklärung ----

  taxProfiles(): Observable<ProfileOverview> {
    return this.http.get<ProfileOverview>('/api/tax-profiles');
  }

  taxProfile(id: string): Observable<ProfileDetail> {
    return this.http.get<ProfileDetail>(`/api/tax-profiles/${id}`);
  }

  /** Legt ein Profil an oder ändert das mit `id`. */
  saveTaxProfile(id: string | null, request: SaveProfileRequest): Observable<{ id: string }> {
    return id ? this.http.put<{ id: string }>(`/api/tax-profiles/${id}`, request) : this.http.post<{ id: string }>('/api/tax-profiles', request);
  }

  deleteTaxProfile(id: string): Observable<void> {
    return this.http.delete<void>(`/api/tax-profiles/${id}`);
  }

  createTaxReturn(profileId: string, year: number): Observable<{ id: string }> {
    return this.http.post<{ id: string }>('/api/tax-returns', { profileId, year });
  }

  taxReturn(id: string): Observable<TaxReturnView> {
    return this.http.get<TaxReturnView>(`/api/tax-returns/${id}`);
  }

  /** Speichert Bereiche und Angaben; die Antwort ist frisch gerechnet. */
  saveTaxReturn(id: string, areas: ReturnArea[], inputs: ReturnInputs): Observable<TaxReturnView> {
    return this.http.put<TaxReturnView>(`/api/tax-returns/${id}`, { areas, inputs });
  }

  /** Gehaltsabrechnungen und Lohnsteuerbescheinigungen (PDF oder ZIP). Das Passwort wird nur zum Öffnen benutzt. */
  uploadWageDocuments(id: string, files: File[], password = ''): Observable<WageUploadResult> {
    const form = new FormData();
    for (const f of files) form.append('files', f, f.name);
    if (password) form.append('password', password);
    return this.http.post<WageUploadResult>(`/api/tax-returns/${id}/wage-documents`, form);
  }

  saveWageDocument(id: string, documentId: string, entries: WageEntryEdit[]): Observable<TaxReturnView> {
    return this.http.put<TaxReturnView>(`/api/tax-returns/${id}/wage-documents/${documentId}`, { entries });
  }

  deleteWageDocument(id: string, documentId: string): Observable<TaxReturnView> {
    return this.http.delete<TaxReturnView>(`/api/tax-returns/${id}/wage-documents/${documentId}`);
  }

  sendTaxReturn(id: string): Observable<TaxReturnView> {
    return this.http.post<TaxReturnView>(`/api/tax-returns/${id}/send`, {});
  }

  markTaxReturnSubmitted(id: string, submitted: boolean): Observable<TaxReturnView> {
    return this.http.post<TaxReturnView>(`/api/tax-returns/${id}/submitted`, { submitted });
  }

  /** Gemeinsam oder einzeln erklären; gilt für beide Personen. */
  setAssessment(id: string, separate: boolean): Observable<TaxReturnView> {
    return this.http.put<TaxReturnView>(`/api/tax-returns/${id}/assessment`, { separate });
  }

  /** Speichert die Krypto-Unterlagen als Krypto-Report; die Antwort ist dessen ID. */
  createTaxReturnDocuments(id: string): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`/api/tax-returns/${id}/documents`, {});
  }

  /** Fragen von vorn beginnen; Profil, Belege und Konten bleiben. */
  resetTaxReturn(id: string): Observable<TaxReturnView> {
    return this.http.post<TaxReturnView>(`/api/tax-returns/${id}/reset`, {});
  }

  markFormTransferred(id: string, form: string, done: boolean): Observable<TaxReturnView> {
    return this.http.put<TaxReturnView>(`/api/tax-returns/${id}/transferred`, { form, done });
  }

  saveNotice(id: string, notice: AssessmentNotice): Observable<TaxReturnView> {
    return this.http.put<TaxReturnView>(`/api/tax-returns/${id}/notice`, notice);
  }

  deleteNotice(id: string): Observable<TaxReturnView> {
    return this.http.delete<TaxReturnView>(`/api/tax-returns/${id}/notice`);
  }

  receipts(id: string): Observable<Receipt[]> {
    return this.http.get<Receipt[]>(`/api/tax-returns/${id}/receipts`);
  }

  uploadReceipts(id: string, question: string, label: string, files: File[]): Observable<{ receipts: Receipt[]; rejected: string[] }> {
    const form = new FormData();
    form.append('question', question);
    form.append('label', label);
    for (const f of files) form.append('files', f, f.name);
    return this.http.post<{ receipts: Receipt[]; rejected: string[] }>(`/api/tax-returns/${id}/receipts`, form);
  }

  deleteReceipt(id: string, receiptId: string): Observable<void> {
    return this.http.delete<void>(`/api/tax-returns/${id}/receipts/${receiptId}`);
  }

  deleteTaxReturn(id: string): Observable<void> {
    return this.http.delete<void>(`/api/tax-returns/${id}`);
  }
}

/** Datei mit ihrem Pfad im gewählten oder abgelegten Ordner (z. B. „Exporte/bitget.csv“). */
export interface UploadFile {
  file: File;
  path: string;
}

/** Pfad im über „Ordner wählen“ gewählten Ordner, sonst der Dateiname. */
export function relativePath(file: File): string {
  const path = (file as File & { webkitRelativePath?: string }).webkitRelativePath;
  return path ? path : file.name;
}
