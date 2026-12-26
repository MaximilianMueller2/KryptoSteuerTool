import { Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi } from '../api/ks-api';
import { AccountLedgerStatus, LedgerFile } from '../api/models';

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
  template: `
    @let s = status();
    <div class="ledger" [class]="'state-' + s.state" data-testid="ledger" [attr.data-state]="s.state">
      <div class="head">
        <mat-icon class="state">{{ icon() }}</mat-icon>
        <div class="grow">
          <p class="headline" data-testid="ledger-headline">
            @switch (s.state) {
              @case ('Empty') {
                @if (hasApi()) {
                  <ng-container i18n="@@ledger.emptyApi">Noch keine Daten. Lade oben einen Export hoch oder richte unten den automatischen Abruf ein.</ng-container>
                } @else {
                  <ng-container i18n="@@ledger.empty">Noch keine Daten. Lade oben einen Export hoch.</ng-container>
                }
              }
              @case ('Gap') {
                <ng-container i18n="@@ledger.gapHead">Lückenlos bis zum <strong>{{ s.completeUntilUtc | date: 'dd.MM.yyyy' }}</strong>, danach fehlen möglicherweise Transaktionen.</ng-container>
              }
              @default {
                @if (s.historyMissingBeforeUtc) {
                  <ng-container i18n="@@ledger.completeFrom">Bei {{ s.account }} hast du jede Transaktion vom <strong>{{ s.historyMissingBeforeUtc | date: 'dd.MM.yyyy' }}</strong> bis zum <strong>{{ s.completeUntilUtc | date: 'dd.MM.yyyy' }}</strong>.</ng-container>
                } @else {
                <ng-container i18n="@@ledger.complete">Bei {{ s.account }} hast du jede Transaktion bis zum <strong>{{ s.completeUntilUtc | date: 'dd.MM.yyyy' }}</strong>.</ng-container>
                }
              }
            }
          </p>
          @if (s.state !== 'Empty') {
            <p class="muted meta" data-testid="ledger-meta">{{ metaText() }}</p>
          }
          @if (s.lastUpdatedUtc) {
            <p class="updated" data-testid="ledger-updated" i18n="@@ledger.updated">Zuletzt aktualisiert am {{ s.lastUpdatedUtc | date: 'dd.MM.yyyy' }} um {{ s.lastUpdatedUtc | date: 'HH:mm' }} Uhr</p>
          }
        </div>
        @if (s.transactionCount > 0) {
          <a matButton [href]="csvUrl()" download data-testid="ledger-download">
            <mat-icon>download</mat-icon> <ng-container i18n="@@ledger.download">Alle Buchungen (CSV)</ng-container>
          </a>
        }
      </div>

      @for (h of s.hints; track h) {
        <div class="banner warn" data-testid="ledger-hint"><mat-icon>{{ s.state === 'Gap' ? 'report' : s.historyMissingBeforeUtc ? 'history' : 'schedule' }}</mat-icon><span class="grow">{{ h }}</span></div>
      }

      @if (s.files.length > 0 || s.api) {
        <button matButton type="button" class="toggle" (click)="open.set(!open())" [attr.aria-expanded]="open()" data-testid="ledger-sources-toggle">
          <mat-icon>{{ open() ? 'expand_less' : 'expand_more' }}</mat-icon>
          <ng-container i18n="@@ledger.sources">Quellen</ng-container>: {{ sourcesText() }}
        </button>
        @if (open()) {
          <ul class="sources" data-testid="ledger-sources">
            @if (s.api; as api) {
              <li>
                <mat-icon>sync</mat-icon>
                <span>{{ apiText() }}</span>
              </li>
            }
            @for (f of filesWithData(); track f.importRunId) {
              <li>
                <mat-icon>description</mat-icon>
                <span><strong class="file">{{ f.fileName }}</strong> · {{ fileText(f) }}</span>
              </li>
            }
            @if (emptyFiles() > 0) {
              <li class="muted" data-testid="ledger-empty-files">
                <mat-icon>layers_clear</mat-icon>
                <span>{{ emptyFiles() === 1 ? '1 weitere Datei' : emptyFiles() + ' weitere Dateien' }} ohne neue Buchungen (Inhalt war schon vorhanden)</span>
              </li>
            }
          </ul>
        }
      }
    </div>
  `,
  styles: `
    :host { display: block; }
    .ledger { margin-top: 12px; padding: 12px 16px; border-radius: 12px; background: var(--mat-sys-surface-container); border-left: 4px solid var(--mat-sys-outline-variant); }
    .ledger.state-Complete { border-left-color: #43a047; }
    .ledger.state-Warning { border-left-color: #f9a825; }
    .ledger.state-Gap { border-left-color: var(--mat-sys-error); }
    .head { display: flex; gap: 12px; align-items: flex-start; flex-wrap: wrap; }
    .head .grow { flex: 1 1 200px; }
    mat-icon.state { flex: none; margin-top: 2px; }
    .state-Complete mat-icon.state { color: var(--ks-ok); }
    .state-Warning mat-icon.state { color: var(--ks-warn); }
    .state-Gap mat-icon.state { color: var(--mat-sys-error); }
    .state-Empty mat-icon.state { color: var(--mat-sys-on-surface-variant); }
    .headline { margin: 0; font: var(--mat-sys-body-large); }
    .meta, .updated { margin: 4px 0 0; font: var(--mat-sys-body-small); }
    .updated { color: var(--mat-sys-on-surface-variant); }
    .banner { margin: 8px 0 0; }
    .toggle { margin-top: 4px; }
    .sources { list-style: none; margin: 4px 0 0; padding: 0; display: grid; gap: 6px; font: var(--mat-sys-body-small); }
    .sources li { display: flex; gap: 8px; align-items: flex-start; }
    .sources mat-icon { font-size: 18px; width: 18px; height: 18px; flex: none; color: var(--mat-sys-primary); }
    .file { overflow-wrap: anywhere; }
  `,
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

  /** „97 Buchungen seit 27.03.2024 · Stand des letzten API-Abrufs“. */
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
