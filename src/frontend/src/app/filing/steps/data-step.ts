import { Component, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../api/ks-api';
import { OverviewStore } from '../../api/overview-store';
import { AccountStats } from '../../api/models';
import { BatchImport } from '../../accounts/batch-import';
import { apiOf, typeIcon } from '../../accounts/account-catalog';
import { FilingDraft } from '../filing-draft';

/** Schritt 1: Jahr wählen und sehen, welche Konten dafür Daten haben; fehlende Exporte lassen sich gleich hier hochladen. */
@Component({
  selector: 'ks-data-step',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, BatchImport],
  template: `
    <h2 i18n="@@dataStep.year">Welches Jahr?</h2>
    <div class="years" data-testid="years">
      @for (y of years(); track y) {
        <button type="button" class="year" [class.selected]="y === draft.year()" [attr.aria-pressed]="y === draft.year()" (click)="draft.year.set(y)" [attr.data-testid]="'year-' + y">
          <strong>{{ y }}</strong>
          <span>{{ hasData(y) ? 'Daten vorhanden' : 'noch keine Daten' }}</span>
        </button>
      }
    </div>

    <h2 i18n="@@dataStep.accounts">Sind alle Konten dabei?</h2>
    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }
    @if (accounts().length === 0) {
      <p class="muted" data-testid="no-accounts" i18n="@@dataStep.empty">Noch keine Daten. Lade die Exporte aller Börsen und Broker hoch, auf denen du Krypto hattest.</p>
    }
    <ul class="accounts">
      @for (a of accounts(); track a.id) {
        <li [attr.data-testid]="'account-' + a.name">
          <mat-icon class="type">{{ icon(a) }}</mat-icon>
          <strong class="grow">{{ a.name }}</strong>
          @if (configured()[a.id]) {
            <button matButton type="button" [disabled]="syncing() !== null" (click)="sync(a)" data-testid="sync">
              <mat-icon>sync</mat-icon> <ng-container i18n="@@dataStep.sync">Neue Buchungen abrufen</ng-container>
            </button>
          }
          @if (a.years.includes(draft.year())) {
            <span class="chip ok" data-testid="has-data"><mat-icon>check</mat-icon> <ng-container i18n="@@dataStep.has">Daten für {{ draft.year() }}</ng-container></span>
          } @else {
            <span class="chip" data-testid="no-data" i18n="@@dataStep.none">Nichts in {{ draft.year() }}</span>
          }
        </li>
      }
    </ul>
    @if (syncing()) { <mat-progress-bar mode="indeterminate" /> }
    @if (synced(); as text) {
      <div class="banner ok" data-testid="sync-result"><mat-icon>check_circle</mat-icon><span class="grow">{{ text }}</span></div>
    }

    @if (store.overview()) {
      <details class="more" [open]="uploading() || uploaded() || !hasData(draft.year())" data-testid="upload">
        <summary i18n="@@dataStep.upload">Fehlt etwas? Exporte hochladen</summary>
        <ks-batch-import [accounts]="accounts()" (changed)="uploaded.set(true); store.refresh()" />
        <p class="muted small"><ng-container i18n="@@dataStep.manage">Wallets und weitere Konten legst du unter</ng-container>&ngsp;<a routerLink="/konten" i18n="@@dataStep.toAccounts">Konten</a>&ngsp;<ng-container i18n="@@dataStep.manage2">an.</ng-container></p>
      </details>
    }
  `,
  styles: `
    h2 { font: var(--mat-sys-title-large); margin: 24px 0 12px; }
    h2:first-child { margin-top: 0; }
    .grow { flex: 1; }
    .small { font: var(--mat-sys-body-small); }
    .years { display: flex; flex-wrap: wrap; gap: 12px; }
    .year {
      display: grid; gap: 2px; padding: 12px 18px; border-radius: 12px; border: 2px solid transparent; background: var(--mat-sys-surface-container-high);
      color: inherit; cursor: pointer; text-align: left;
    }
    .year strong { font: var(--mat-sys-title-large); }
    .year span { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .year.selected { border-color: var(--mat-sys-primary); }
    .accounts { list-style: none; margin: 0 0 12px; padding: 0; }
    .accounts li { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; padding: 12px 0; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .type { color: var(--mat-sys-primary); }
    @media (max-width: 600px) {
      .years { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; }
    }
  `,
})
export class DataStep {
  protected readonly draft = inject(FilingDraft);
  protected readonly store = inject(OverviewStore);
  private readonly api = inject(KsApi);

  /** Der Nutzer kommt mit „Export hochladen“ aus dem Prüfen: Der Upload steht dann schon offen. */
  readonly uploading = input(false);
  /** Nach dem ersten Upload gibt es Daten; der Bereich bleibt trotzdem offen, sonst verschwände die Erfolgsmeldung. */
  protected readonly uploaded = signal(false);

  private readonly batch = viewChild(BatchImport);
  /** Hochgeladenes ist geprüft, aber noch nicht übernommen; ohne Hinweis fehlten die Buchungen unbemerkt. */
  readonly waiting = computed(() => this.batch()?.waiting() ?? false);

  protected readonly accounts = computed<AccountStats[]>(() => this.store.overview()?.accountStats ?? []);
  /** Jahre mit Daten plus die letzten vier Jahre, damit man auch vor dem ersten Import (und für Nachzügler-Jahre) ein Jahr wählen kann. */
  protected readonly years = computed(() => {
    const now = new Date().getFullYear();
    return [...new Set([...(this.store.overview()?.years ?? []), now - 3, now - 2, now - 1, now])].sort((a, b) => a - b);
  });

  /** Konten mit hinterlegtem API-Key. */
  protected readonly configured = signal<Record<string, boolean>>({});
  protected readonly syncing = signal<string | null>(null);
  protected readonly synced = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    const asked = new Set<string>();
    effect(() => {
      for (const a of this.accounts()) {
        const provider = apiOf(a.platform)?.key;
        if (!provider || asked.has(a.id)) continue;
        asked.add(a.id);
        // Ohne Auskunft bleibt nur der Abruf-Knopf weg; hochladen geht trotzdem.
        this.api.connectionStatus(a.id, provider).subscribe({ next: (s) => this.configured.update((all) => ({ ...all, [a.id]: s.configured })), error: () => undefined });
      }
    });
  }

  protected hasData(year: number): boolean {
    return this.store.overview()?.years.includes(year) ?? false;
  }

  protected icon(a: AccountStats): string {
    return typeIcon(a.type);
  }

  protected sync(a: AccountStats): void {
    const provider = apiOf(a.platform)?.key;
    if (!provider) return;
    this.syncing.set(a.id);
    this.synced.set(null);
    this.error.set(null);
    this.api.syncAccount(a.id, provider).subscribe({
      next: (r) => {
        this.syncing.set(null);
        const failed = r.failedSections.length > 0 ? ` Nicht abrufbar: ${r.failedSections.join(', ')}.` : '';
        this.synced.set(`${a.name}: ${r.import.new.toLocaleString('de-DE')} neue ${r.import.new === 1 ? 'Buchung' : 'Buchungen'}.${failed}`);
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.syncing.set(null);
        this.error.set(errorMessage(e));
      },
    });
  }
}
