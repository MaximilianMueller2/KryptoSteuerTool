import { Injectable, computed, signal } from '@angular/core';
import { FilingDetail, TaxRunRequest } from '../api/models';

/** Angaben der Formularstrecke; jede Strecke hat ihren eigenen Zustand (im Wizard bereitgestellt). */
@Injectable()
export class FilingDraft {
  readonly year = signal(new Date().getFullYear() - 1);
  readonly label = signal('');
  readonly taxpayerName = signal('');
  readonly lossCarry = signal(0);
  /** Der Verlustvortrag wurde von Hand eingetragen (oder aus einer Meldung übernommen) und wird nicht automatisch überschrieben. */
  readonly lossCarryEdited = signal(false);
  readonly otherSales = signal(0);
  readonly section22Expenses = signal(0);
  readonly reform = signal(false);
  /** Konten eines Steuerprofils, wenn die Vorlage darauf beschränkt war; sonst zählen alle Konten. */
  readonly accountIds = signal<string[] | null>(null);

  /** Bezeichnung für die Übersicht; ohne Eingabe „Steuererklärung <Jahr>“. */
  readonly effectiveLabel = computed(() => this.label().trim() || `Steuererklärung ${this.year()}`);

  readonly request = computed<TaxRunRequest>(() => ({
    year: this.year(),
    applyReform2027: this.reform(),
    lossCarryForwardInEur: Number(this.lossCarry()) || 0,
    otherPrivateSalesGainEur: Number(this.otherSales()) || 0,
    section22ExpensesEur: Number(this.section22Expenses()) || 0,
    ...(this.accountIds() ? { accountIds: this.accountIds()! } : {}),
  }));

  /** Übernimmt die Angaben einer gespeicherten Meldung (z. B. „Neu erstellen“ nach geänderten Daten). */
  load(filing: FilingDetail): void {
    this.year.set(filing.year);
    this.label.set(filing.label ?? '');
    this.taxpayerName.set(filing.taxpayerName ?? '');
    this.lossCarry.set(filing.request.lossCarryForwardInEur ?? 0);
    this.lossCarryEdited.set(true);
    this.otherSales.set(filing.request.otherPrivateSalesGainEur ?? 0);
    this.section22Expenses.set(filing.request.section22ExpensesEur ?? 0);
    this.reform.set(filing.request.applyReform2027 ?? false);
    this.accountIds.set(filing.request.accountIds ?? null);
  }
}
