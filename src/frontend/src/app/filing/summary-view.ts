import { Component, computed, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AccountBreakdown, NonCryptoRow, TaxRunRequest, YearSummary } from '../api/models';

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

/** Ergebnis und Angaben eines Krypto-Reports: zuerst die Zahlen für die Steuererklärung, dann die Aufteilung je Konto. */
@Component({
  selector: 'ks-summary-view',
  imports: [DecimalPipe, MatButtonModule, MatIconModule],
  template: `
    @let d = data();
    @if (status()) {
      @if (d.isDraft) {
        <div class="banner warn" data-testid="draft"><mat-icon>edit_note</mat-icon>
          <span class="grow" i18n="@@summary.draft">Vorläufig: {{ d.findings }} {{ d.findings === 1 ? 'Punkt ist' : 'Punkte sind' }} noch offen. Die Zahlen können sich noch ändern.</span>
          <button matButton type="button" (click)="toReview.emit()" data-testid="to-review" i18n="@@summary.toReview">Punkte klären</button>
        </div>
      } @else {
        <div class="banner ok" data-testid="final"><mat-icon>verified</mat-icon>
          <span class="grow" i18n="@@summary.final">Alles geklärt, die Zahlen sind vollständig.</span>
        </div>
      }
    }

    <section class="block">
      <h3 i18n="@@summary.result">Das kommt in die Steuererklärung</h3>
      <div class="tiles">
        <div class="tile" data-testid="tile-23">
          <div class="title" i18n="@@summary.s23">Krypto-Verkäufe und Tausch</div>
          <div class="muted small">Anlage SO · § 23 EStG</div>
          <div class="big" data-testid="taxable">{{ d.summary.section23.taxableEur | number: '1.2-2' }} €</div>
          <div class="muted small" i18n="@@summary.taxable">zu versteuern</div>
          <p class="explain">
            <ng-container i18n="@@summary.gain">Gewinn/Verlust:</ng-container>&nbsp;<strong data-testid="net">{{ d.summary.section23.netEur | number: '1.2-2' }} €</strong>.
            @if (d.summary.section23.belowFreigrenze) {
              <ng-container i18n="@@summary.below">Unter {{ d.summary.section23.freigrenzeEur | number: '1.0-0' }} € im Jahr bleibt der Gewinn steuerfrei.</ng-container>
            } @else {
              <ng-container i18n="@@summary.above">Ab {{ d.summary.section23.freigrenzeEur | number: '1.0-0' }} € im Jahr ist der ganze Gewinn zu versteuern.</ng-container>
            }
          </p>
        </div>
        <div class="tile" data-testid="tile-22">
          <div class="title" i18n="@@summary.s22">Staking, Zinsen und Co.</div>
          <div class="muted small">Anlage SO · § 22 Nr. 3 EStG</div>
          <div class="big">{{ d.summary.section22.taxableEur | number: '1.2-2' }} €</div>
          <div class="muted small" i18n="@@summary.taxable2">zu versteuern</div>
          <p class="explain"><ng-container i18n="@@summary.income">Einnahmen</ng-container> {{ d.summary.section22.incomeEur | number: '1.2-2' }} €,
            <ng-container i18n="@@summary.freigrenze22">steuerfrei unter {{ d.summary.section22.freigrenzeEur | number: '1.0-0' }} € im Jahr.</ng-container></p>
        </div>
        <div class="tile" data-testid="tile-futures">
          <div class="title" i18n="@@summary.futures">Futures</div>
          <div class="muted small" i18n="@@summary.futuresLaw">Anlage KAP · Termingeschäfte</div>
          <div class="big" data-testid="futures-net">{{ d.summary.futures.netEur | number: '1.2-2' }} €</div>
          <div class="muted small" i18n="@@summary.futuresResult">Ergebnis</div>
          <p class="explain">{{ d.summary.futures.records }} <ng-container i18n="@@summary.futuresRecords">Buchungen. Eine Haltefrist gibt es hier nicht.</ng-container></p>
        </div>
      </div>
    </section>

    @if (d.byAccount.length > 1) {
      <section class="block">
        <h3 i18n="@@summary.byAccount">Je Konto</h3>
        <div class="table-wrap">
          <table class="data" data-testid="by-account">
            <thead>
              <tr>
                <th i18n="@@summary.hAccount">Konto</th><th class="num" i18n="@@summary.hSales">Verkäufe</th>
                <th class="num" i18n="@@summary.h23">Gewinn/Verlust €</th><th class="num" i18n="@@summary.h22">Staking und Co. €</th>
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

    @if (inputs().length > 0) {
      <section class="block">
        <h3 i18n="@@summary.inputs">Deine Zusatzangaben</h3>
        <dl class="inputs" data-testid="inputs">
          @for (i of inputs(); track i.label) { <div><dt>{{ i.label }}</dt><dd>{{ i.value }}</dd></div> }
        </dl>
      </section>
    }

    @if (d.nonCrypto?.length) {
      <details class="more" data-testid="non-crypto">
        <summary i18n="@@summary.nonCrypto">Aktien, Zinsen und Geldbewegungen (zählen hier nicht mit)</summary>
        <p class="muted" i18n="@@summary.nonCryptoHint">
          Aktien, Dividenden und Zinsen gehören in die Anlage KAP. Die Zahlen dafür stehen auf der Jahressteuerbescheinigung deines Brokers.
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
      </details>
    }
  `,
  styles: `
    .block { margin-top: 24px; }
    .block h3 { font: var(--mat-sys-title-medium); margin: 0 0 8px; }
    .inputs { margin: 0; display: grid; gap: 0; }
    .inputs > div { display: grid; grid-template-columns: minmax(0, 260px) minmax(0, max-content); align-items: center; gap: 12px; padding: 6px 0; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .inputs dt { color: var(--mat-sys-on-surface-variant); }
    .inputs dd { margin: 0; font-weight: 500; }
    .tiles { display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 12px; }
    .tile { background: var(--mat-sys-surface-container-high); border-radius: 16px; padding: 16px 20px; }
    .title { font: var(--mat-sys-title-small); }
    .small { font: var(--mat-sys-body-small); }
    .big { font: var(--mat-sys-headline-large); margin-top: 12px; font-variant-numeric: tabular-nums; }
    .explain { margin: 8px 0 0; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-medium); }
    tfoot th { border-top: 2px solid var(--mat-sys-outline); }
    .block:first-child { margin-top: 0; }
  `,
})
export class SummaryView {
  readonly data = input.required<SummaryData>();
  /** Ob das Banner mit dem Stand (vorläufig oder vollständig) gezeigt wird. */
  readonly status = input(true);
  readonly toReview = output<void>();

  /** Nur Angaben, die gemacht wurden; Nullen und „nicht angewendet“ lenken ab. */
  protected readonly inputs = computed(() => {
    const { request, taxpayerName } = this.data();
    const euro = (v: number) => v.toLocaleString('de-DE', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' €';
    return [
      { label: 'Name', value: taxpayerName },
      { label: 'Verluste aus Vorjahren', value: request.lossCarryForwardInEur ? euro(request.lossCarryForwardInEur) : null },
      { label: 'Andere private Verkäufe', value: request.otherPrivateSalesGainEur ? euro(request.otherPrivateSalesGainEur) : null },
      { label: 'Kosten für Staking und Co.', value: request.section22ExpensesEur ? euro(request.section22ExpensesEur) : null },
      { label: 'Gesetzentwurf ab 2027', value: request.applyReform2027 ? 'angewendet (Vorschau)' : null },
    ].filter((i): i is { label: string; value: string } => !!i.value);
  });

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
