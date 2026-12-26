import { Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi } from '../../../core/api/ks-api';
import { AccountLedgerStatus, LedgerFile } from '../../../core/api/models';

const day = (iso: string) => new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' });
const dayTime = (iso: string) => `${day(iso)} ${new Date(iso).toLocaleTimeString('de-DE', { hour: '2-digit', minute: '2-digit' })}`;
const count = (n: number) => n.toLocaleString('de-DE');

/**
 * Datenbestand eines Kontos: „Bei Bitget hast du jede Transaktion bis zum …“, zuletzt aktualisiert, Lücken und Hinweise,
 * woher die Daten stammen, und die fortlaufende CSV zum Herunterladen.
 */
@Component({
  selector: 'ks-ledger-card',
  imports: [DatePipe, MatButtonModule, MatIconModule],
  templateUrl: './ledger-card.html',
  styleUrl: './ledger-card.scss',
})
export class LedgerCard {
  private readonly api = inject(KsApi);

  readonly status = input.required<AccountLedgerStatus>();
  /** Ob das Konto über die API synchronisiert werden kann. */
  readonly hasApi = input(false);

  protected readonly open = signal(false);
  protected readonly csvUrl = computed(() => this.api.ledgerCsvUrl(this.status().accountId));

  protected readonly icon = computed(() => {
    switch (this.status().state) {
      case 'Complete': return 'verified';
      case 'Warning': return 'schedule';
      case 'Gap': return 'report';
      default: return 'inventory_2';
    }
  });

  /** „97 Buchungen seit 01.02.2025 · Stand des letzten API-Abrufs“. */
  protected readonly metaText = computed(() => {
    const s = this.status();
    const since = s.firstTransactionUtc ? ` seit ${day(s.firstTransactionUtc)}` : '';
    const basis = s.basis === 'Api' ? 'Stand des letzten API-Abrufs' : 'letzte Buchung deiner Dateien';
    return `${count(s.transactionCount)} Buchungen${since} · ${basis}`;
  });

  protected readonly apiText = computed(() => {
    const s = this.status();
    if (!s.api) return '';
    const deadline = s.nextSyncDeadlineUtc
      ? ` · nächster Abruf spätestens am ${day(s.nextSyncDeadlineUtc)} (die API reicht ${s.api.historyLimitDays} Tage zurück)`
      : '';
    return `API-Abrufe: ${s.api.syncs}, zuletzt am ${dayTime(s.api.lastSyncAtUtc)} Uhr${deadline}`;
  });

  protected fileText(f: LedgerFile): string {
    const period = f.fromUtc && f.toUtc ? `${day(f.fromUtc)} – ${day(f.toUtc)} · ` : '';
    return `${period}hochgeladen am ${day(f.committedAtUtc)} · ${count(f.newTransactions)} neue Buchungen`;
  }

  /** Dateien, die Buchungen beigetragen haben; Wiederholungen ohne Neues werden nur gezählt. */
  protected readonly filesWithData = computed(() => this.status().files.filter((f) => f.newTransactions > 0));
  protected readonly emptyFiles = computed(() => this.status().files.length - this.filesWithData().length);

  protected readonly sourcesText = computed(() => {
    const s = this.status();
    const parts: string[] = [];
    if (s.files.length > 0) parts.push(s.files.length === 1 ? '1 Datei' : `${s.files.length} Dateien`);
    if (s.api) parts.push(s.api.syncs === 1 ? '1 API-Abruf' : `${s.api.syncs} API-Abrufe`);
    return parts.join(', ');
  });
}
