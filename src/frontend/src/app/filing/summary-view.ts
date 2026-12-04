import { Component, computed, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AccountBreakdown, AccountStats, NonCryptoRow, TaxRunRequest, YearSummary } from '../api/models';

export interface SummaryData {
  year: number;
  label: string;
  taxpayerName: string | null;
  request: TaxRunRequest;
  summary: YearSummary;
  byAccount: AccountBreakdown[];
  findings: number;
  isDraft: boolean;
  /** Buchungen ohne Krypto-Bezug, getrennt aufgeführt (nur in der Vorschau). */
  nonCrypto?: NonCryptoRow[] | null;
}

/** Übersicht aller Angaben und des Ergebnisses; in der Formularstrecke mit „Ändern“-Knöpfen, bei gespeicherten Meldungen nur lesend. */
@Component({
  selector: 'ks-summary-view',
  imports: [DecimalPipe, MatButtonModule, MatIconModule],
  template: `
    @let d = data();
    @if (d.isDraft) {
      <div class="banner warn" data-testid="draft"><mat-icon>edit_note</mat-icon>
        <span class="grow">
          <ng-container i18n="@@summary.draft">Entwurf: {{ d.findings }} {{ d.findings === 1 ? 'offener Punkt' : 'offene Punkte' }}. Die Zahlen können sich noch ändern, wenn du sie klärst.</ng-container>
        </span>
        @if (editable()) { <button matButton type="button" (click)="edit.emit(3)" i18n="@@summary.toReview">Punkte klären</button> }
      </div>
    } @else {
      <div class="banner ok" data-testid="final"><mat-icon>verified</mat-icon>
        <span class="grow" i18n="@@summary.final">Vollständig: keine offenen Punkte.</span>
      </div>
    }

    <section class="block">
      <h3 i18n="@@summary.inputs">Deine Angaben</h3>
      <dl class="inputs" data-testid="inputs">
        <div><dt i18n="@@summary.year">Steuerjahr</dt><dd>{{ d.year }}</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(0)" i18n="@@summary.change">Ändern</button> }</div>
        <div><dt i18n="@@summary.label">Bezeichnung</dt><dd>{{ d.label }}</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(0)" i18n="@@summary.change2">Ändern</button> }</div>
        <div><dt i18n="@@summary.name">Name auf dem Deckblatt</dt><dd>{{ d.taxpayerName || '–' }}</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(0)" i18n="@@summary.change3">Ändern</button> }</div>
        @if (accounts().length > 0) {
          <div>
            <dt i18n="@@summary.accounts">Konten</dt>
            <dd>
              @for (a of accounts(); track a.id) {
                <span class="acc" [class.missing]="!a.years.includes(d.year)">
                  <mat-icon>{{ a.years.includes(d.year) ? 'check_circle' : 'remove_circle_outline' }}</mat-icon>{{ a.name }}
                </span>
              }
            </dd>
            @if (editable()) { <button matButton type="button" (click)="edit.emit(1)" i18n="@@summary.change4">Ändern</button> }
          </div>
        }
        <div><dt i18n="@@summary.open">Offene Punkte</dt><dd>{{ d.findings }}</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(3)" i18n="@@summary.change5">Ändern</button> }</div>
        <div><dt i18n="@@summary.loss">Verlustvortrag</dt><dd>{{ (d.request.lossCarryForwardInEur ?? 0) | number: '1.2-2' }} €</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(4)" i18n="@@summary.change6">Ändern</button> }</div>
        <div><dt i18n="@@summary.other">Andere private Verkäufe</dt><dd>{{ (d.request.otherPrivateSalesGainEur ?? 0) | number: '1.2-2' }} €</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(4)" i18n="@@summary.change7">Ändern</button> }</div>
        <div><dt i18n="@@summary.expenses">Werbungskosten Staking und Co.</dt><dd>{{ (d.request.section22ExpensesEur ?? 0) | number: '1.2-2' }} €</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(4)" i18n="@@summary.change8">Ändern</button> }</div>
        <div><dt i18n="@@summary.reform">Reform-Entwurf 2027</dt><dd>{{ d.request.applyReform2027 ? 'angewendet' : 'nicht angewendet' }}</dd>@if (editable()) { <button matButton type="button" (click)="edit.emit(4)" i18n="@@summary.change9">Ändern</button> }</div>
      </dl>
    </section>

    <section class="block">
      <h3 i18n="@@summary.result">Ergebnis für die Steuererklärung</h3>
      <div class="tiles">
        <div class="tile" data-testid="tile-23">
          <div class="title" i18n="@@summary.s23">Krypto-Verkäufe und Tausch</div>
          <div class="muted small">§ 23 EStG · Anlage SO</div>
          <div class="big" data-testid="taxable">{{ d.summary.section23.taxableEur | number: '1.2-2' }} €</div>
          <div class="muted small" i18n="@@summary.taxable">steuerpflichtig</div>
          <p class="explain">
            <ng-container i18n="@@summary.gain">Gewinn/Verlust:</ng-container>&nbsp;<strong data-testid="net">{{ d.summary.section23.netEur | number: '1.2-2' }} €</strong>.
            @if (d.summary.section23.belowFreigrenze) {
              <ng-container i18n="@@summary.below">Unter der Freigrenze von {{ d.summary.section23.freigrenzeEur | number: '1.0-0' }} €, daher steuerfrei.</ng-container>
            } @else {
              <ng-container i18n="@@summary.above">Freigrenze von {{ d.summary.section23.freigrenzeEur | number: '1.0-0' }} € erreicht: der ganze Gewinn ist steuerpflichtig.</ng-container>
            }
          </p>
        </div>
        <div class="tile" data-testid="tile-22">
          <div class="title" i18n="@@summary.s22">Staking, Zinsen und Co.</div>
          <div class="muted small">§ 22 Nr. 3 EStG · Anlage SO</div>
          <div class="big">{{ d.summary.section22.taxableEur | number: '1.2-2' }} €</div>
          <div class="muted small" i18n="@@summary.taxable2">steuerpflichtig</div>
          <p class="explain"><ng-container i18n="@@summary.income">Einnahmen</ng-container> {{ d.summary.section22.incomeEur | number: '1.2-2' }} €,
            <ng-container i18n="@@summary.freigrenze22">Freigrenze {{ d.summary.section22.freigrenzeEur | number: '1.0-0' }} €.</ng-container></p>
        </div>
        <div class="tile" data-testid="tile-futures">
          <div class="title" i18n="@@summary.futures">Futures</div>
          <div class="muted small" i18n="@@summary.futuresLaw">Termingeschäfte · Anlage KAP</div>
          <div class="big" data-testid="futures-net">{{ d.summary.futures.netEur | number: '1.2-2' }} €</div>
          <div class="muted small" i18n="@@summary.futuresResult">Ergebnis</div>
          <p class="explain">{{ d.summary.futures.records }} <ng-container i18n="@@summary.futuresRecords">Buchungen, ohne Haltefrist.</ng-container></p>
        </div>
      </div>
    </section>

    @if (d.byAccount.length > 0) {
      <section class="block">
        <h3 i18n="@@summary.byAccount">Aufschlüsselung je Konto</h3>
        <p class="muted" i18n="@@summary.byAccountHint">So setzt sich das Gesamtergebnis aus deinen Brokern und Börsen zusammen. Die Steuer rechnet mit der Summe.</p>
        <div class="table-wrap">
          <table class="data" data-testid="by-account">
            <thead>
              <tr>
                <th i18n="@@summary.hAccount">Konto</th><th class="num" i18n="@@summary.hSales">Verkäufe</th>
                <th class="num" i18n="@@summary.h23">§ 23 Gewinn/Verlust €</th><th class="num" i18n="@@summary.h22">Staking und Co. €</th>
                <th class="num" i18n="@@summary.hFut">Futures €</th>
              </tr>
            </thead>
            <tbody>
              @for (a of d.byAccount; track a.accountId) {
                <tr>
                  <td>{{ a.account }}</td><td class="num">{{ a.disposals }}</td>
                  <td class="num">{{ a.section23NetEur | number: '1.2-2' }}</td><td class="num">{{ a.incomeEur | number: '1.2-2' }}</td>
                  <td class="num">{{ a.futuresNetEur | number: '1.2-2' }}</td>
                </tr>
              }
            </tbody>
            <tfoot>
              <tr data-testid="total">
                <th i18n="@@summary.total">Gesamt</th><th class="num">{{ totals().disposals }}</th>
                <th class="num">{{ totals().s23 | number: '1.2-2' }}</th><th class="num">{{ totals().income | number: '1.2-2' }}</th>
                <th class="num">{{ totals().futures | number: '1.2-2' }}</th>
              </tr>
            </tfoot>
          </table>
        </div>
      </section>
    }

    @if (d.nonCrypto?.length) {
      <section class="block" data-testid="non-crypto">
        <h3 i18n="@@summary.nonCrypto">Nicht-Krypto-Buchungen (nicht Teil dieser Berechnung)</h3>
        <p class="muted" i18n="@@summary.nonCryptoHint">
          Diese Buchungen sind importiert, zählen aber nicht zu den Krypto-Ergebnissen oben. Wertpapiere, Dividenden und Zinsen gehören in die
          Anlage KAP; maßgeblich ist dort die Jahressteuerbescheinigung deines Brokers. Euro-Ein- und Auszahlungen sind reine Geldbewegungen.
        </p>
        <div class="table-wrap">
          <table class="data">
            <thead>
              <tr>
                <th i18n="@@summary.ncAccount">Konto</th><th i18n="@@summary.ncCategory">Bereich</th><th class="num" i18n="@@summary.ncCount">Buchungen</th>
                <th class="num" i18n="@@summary.ncIn">Euro ein</th><th class="num" i18n="@@summary.ncOut">Euro aus</th>
              </tr>
            </thead>
            <tbody>
              @for (r of d.nonCrypto; track r.accountId + r.category) {
                <tr>
                  <td>{{ r.account }}</td><td>{{ r.category }}</td><td class="num">{{ r.count }}</td>
                  <td class="num">{{ r.eurInEur | number: '1.2-2' }}</td><td class="num">{{ r.eurOutEur | number: '1.2-2' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    }
  `,
  styles: `
    .block { margin-top: 24px; }
    .block h3 { font: var(--mat-sys-title-medium); margin: 0 0 8px; }
    .inputs { margin: 0; display: grid; gap: 0; }
    .inputs > div { display: grid; grid-template-columns: 240px 1fr auto; align-items: center; gap: 12px; padding: 6px 0; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .inputs dt { color: var(--mat-sys-on-surface-variant); }
    .inputs dd { margin: 0; font-weight: 500; }
    .acc { display: inline-flex; align-items: center; gap: 4px; margin-right: 12px; }
    .acc mat-icon { font-size: 18px; width: 18px; height: 18px; color: #66bb6a; }
    .acc.missing { color: var(--mat-sys-on-surface-variant); }
    .acc.missing mat-icon { color: var(--mat-sys-on-surface-variant); }
    .tiles { display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 12px; }
    .tile { background: var(--mat-sys-surface-container-high); border-radius: 16px; padding: 16px 20px; }
    .title { font: var(--mat-sys-title-small); }
    .small { font: var(--mat-sys-body-small); }
    .big { font: var(--mat-sys-headline-large); margin-top: 12px; font-variant-numeric: tabular-nums; }
    .explain { margin: 8px 0 0; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-medium); }
    tfoot th { border-top: 2px solid var(--mat-sys-outline); }
    @media (max-width: 640px) {
      .inputs > div { grid-template-columns: 1fr auto; }
      .inputs dt { grid-column: 1 / -1; }
    }
  `,
})
export class SummaryView {
  readonly data = input.required<SummaryData>();
  readonly accounts = input<AccountStats[]>([]);
  readonly editable = input(false);
  /** Index des Schritts, zu dem „Ändern“ springen soll. */
  readonly edit = output<number>();

  protected readonly totals = computed(() => {
    const rows = this.data().byAccount;
    return {
      disposals: rows.reduce((s, r) => s + r.disposals, 0),
      s23: rows.reduce((s, r) => s + r.section23NetEur, 0),
      income: rows.reduce((s, r) => s + r.incomeEur, 0),
      futures: rows.reduce((s, r) => s + r.futuresNetEur, 0),
    };
  });
}
