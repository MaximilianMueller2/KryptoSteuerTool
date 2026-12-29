import { Injectable, computed, signal } from '@angular/core';
import { FilingDetail, LossCarryResult, TaxRunRequest } from '../../core/api/models';
import { reportName } from './report-name';

/** Angaben der Formularstrecke; jede Strecke hat ihren eigenen Zustand (im Wizard bereitgestellt). */
@Injectable()
export class FilingDraft {
  readonly year = signal(new Date().getFullYear() - 1);
  readonly label = signal('');
  readonly taxpayerName = signal('');
  readonly lossCarry = signal(0);
  /** Der Verlustvortrag wurde von Hand eingetragen (oder aus einem Krypto-Report übernommen) und wird nicht automatisch überschrieben. */
  readonly lossCarryEdited = signal(false);
  /** Aus den Vorjahren berechneter Verlustvortrag (Vorschlag). */
  readonly lossCarryAuto = signal<LossCarryResult | null>(null);
  /** Der eingetragene Vortrag weicht von den eigenen Daten ab, etwa weil seit dem letzten Report Buchungen dazukamen. */
  readonly lossCarryDiffers = computed(() => {
    const auto = this.lossCarryAuto();
    return auto !== null && Math.abs(toCents(auto.carryInEur) - (Number(this.lossCarry()) || 0)) >= 0.005;
  });
  readonly otherSales = signal(0);
  readonly section22Expenses = signal(0);
  readonly reform = signal(false);
  /** Konten eines Steuerprofils, wenn die Vorlage darauf beschränkt war; sonst zählen alle Konten. */
  readonly accountIds = signal<string[] | null>(null);

  /** Bezeichnung in der Übersicht; ohne Eingabe „Krypto-Report <Jahr>“. */
  readonly effectiveLabel = computed(() => reportName({ year: this.year(), label: this.label() }));
  /** Der Reform-Entwurf betrifft erst Coins, die nach 2026 angeschafft werden. */
  readonly reformPossible = computed(() => this.year() >= 2027);

  readonly request = computed<TaxRunRequest>(() => ({
    year: this.year(),
    applyReform2027: this.reform() && this.reformPossible(),
    lossCarryForwardInEur: Number(this.lossCarry()) || 0,
    otherPrivateSalesGainEur: Number(this.otherSales()) || 0,
    section22ExpensesEur: Number(this.section22Expenses()) || 0,
    ...(this.accountIds() ? { accountIds: this.accountIds()! } : {}),
  }));

  /** Übernimmt den aus den Vorjahren berechneten Verlustvortrag. */
  applyLossCarry(): void {
    const auto = this.lossCarryAuto();
    if (!auto) return;
    this.lossCarry.set(toCents(auto.carryInEur));
    this.lossCarryEdited.set(false);
  }

  /** Übernimmt die Angaben eines gespeicherten Krypto-Reports, um ihn zu ändern oder neu zu berechnen. */
  load(filing: FilingDetail): void {
    this.year.set(filing.year);
    const name = reportName(filing);
    this.label.set(name === reportName({ year: filing.year }) ? '' : name);
    this.taxpayerName.set(filing.taxpayerName ?? '');
    this.lossCarry.set(filing.request.lossCarryForwardInEur ?? 0);
    this.lossCarryEdited.set(true);
    this.otherSales.set(filing.request.otherPrivateSalesGainEur ?? 0);
    this.section22Expenses.set(filing.request.section22ExpensesEur ?? 0);
    this.reform.set(filing.request.applyReform2027 ?? false);
    this.accountIds.set(filing.request.accountIds ?? null);
  }
}

/** Auf Cent runden (Anzeige und Eingabefeld). */
const toCents = (value: number): number => Math.round(value * 100) / 100;
