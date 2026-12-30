import { Component, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Alert } from '../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { OverviewStore } from '../../../../core/stores/overview-store';
import { AccountStats, keepsBookings } from '../../../../core/api/models';
import { BatchImport } from '../../../../core/upload/batch-import/batch-import';
import { apiOf, knownProvider } from '../../../accounts/account-catalog';
import { ProviderLogo } from '../../../accounts/provider-logo/provider-logo';
import { FilingDraft } from '../../filing-draft';

/** Schritt 1: Jahr wählen und sehen, welche Konten dafür Daten haben; fehlende Exporte lassen sich gleich hier hochladen. */
@Component({
  selector: 'ks-data-step',
  imports: [Alert, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, BatchImport, ProviderLogo],
  templateUrl: './data-step.html',
  styleUrl: './data-step.scss',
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

  protected readonly accounts = computed<AccountStats[]>(() => (this.store.overview()?.accountStats ?? []).filter(keepsBookings));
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

  protected logo(a: AccountStats): string | undefined {
    return knownProvider(a.platform)?.logo;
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
