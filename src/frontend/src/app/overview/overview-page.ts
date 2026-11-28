import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { DisposalReport, TaxRunResult } from '../api/models';

@Component({
  selector: 'ks-overview-page',
  imports: [
    DecimalPipe, DatePipe, FormsModule, RouterLink, MatButtonModule, MatCheckboxModule, MatExpansionModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatProgressBarModule,
  ],
  template: `
    <div class="page-head">
      <div class="step-no" i18n="@@report.step">Schritt 4</div>
      <h1 i18n="@@report.title">Steuerreport</h1>
      <p i18n="@@report.lead">Wähle das Jahr. Du siehst sofort, was steuerpflichtig ist, und kannst den Report für die Steuererklärung herunterladen.</p>
    </div>

    <div class="years" data-testid="years">
      @for (y of years(); track y) {
        <button type="button" class="year" [class.selected]="y === year()" (click)="select(y)" [attr.data-testid]="'year-' + y">{{ y }}</button>
      }
    </div>
    @if (busy()) { <mat-progress-bar mode="indeterminate" class="progress" /> }

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (result(); as r) {
      @if (r.isDraft) {
        <div class="banner warn" data-testid="draft"><mat-icon>edit_note</mat-icon>
          <span class="grow"><ng-container i18n="@@report.draft">Entwurf: Es sind noch</ng-container> {{ r.counts.findings }}
            <ng-container i18n="@@report.draft2">Punkte offen. Die Zahlen können sich noch ändern.</ng-container></span>
          <a matButton="filled" routerLink="/pruefung" i18n="@@report.toReview">Jetzt prüfen</a>
        </div>
      } @else {
        <div class="banner ok" data-testid="final"><mat-icon>verified</mat-icon>
          <span class="grow" i18n="@@report.final">Keine offenen Punkte – der Report ist vollständig.</span>
        </div>
      }

      <div class="tiles">
        <section class="tile" data-testid="tile-23">
          <h2 i18n="@@report.s23">Krypto-Verkäufe und Tausch</h2>
          <div class="muted small">§ 23 EStG · Anlage SO</div>
          <div class="big" data-testid="taxable">{{ r.summary.section23.taxableEur | number: '1.2-2' }} €</div>
          <div class="muted" i18n="@@report.taxable">steuerpflichtig</div>
          <p class="explain">
            <ng-container i18n="@@report.gain">Gewinn/Verlust</ng-container>
            <strong data-testid="net"> {{ r.summary.section23.netEur | number: '1.2-2' }} €</strong>.
            @if (r.summary.section23.belowFreigrenze) {
              <ng-container i18n="@@report.below">Unter der Freigrenze von {{ r.summary.section23.freigrenzeEur | number: '1.0-0' }} €, daher steuerfrei.</ng-container>
            } @else {
              <ng-container i18n="@@report.above">Freigrenze von {{ r.summary.section23.freigrenzeEur | number: '1.0-0' }} € erreicht: der ganze Gewinn ist steuerpflichtig.</ng-container>
            }
          </p>
        </section>
        <section class="tile" data-testid="tile-22">
          <h2 i18n="@@report.s22">Staking, Zinsen und Co.</h2>
          <div class="muted small">§ 22 Nr. 3 EStG · Anlage SO</div>
          <div class="big">{{ r.summary.section22.taxableEur | number: '1.2-2' }} €</div>
          <div class="muted" i18n="@@report.taxable2">steuerpflichtig</div>
          <p class="explain">
            <ng-container i18n="@@report.income">Einnahmen</ng-container> {{ r.summary.section22.incomeEur | number: '1.2-2' }} €.
            <ng-container i18n="@@report.s22hint">Freigrenze {{ r.summary.section22.freigrenzeEur | number: '1.0-0' }} €.</ng-container>
          </p>
        </section>
        <section class="tile" data-testid="tile-futures">
          <h2 i18n="@@report.futures">Futures</h2>
          <div class="muted small" i18n="@@report.futuresLaw">Termingeschäfte · Anlage KAP</div>
          <div class="big" data-testid="futures-net">{{ r.summary.futures.netEur | number: '1.2-2' }} €</div>
          <div class="muted" i18n="@@report.futuresResult">Ergebnis</div>
          <p class="explain">
            {{ r.summary.futures.records }} <ng-container i18n="@@report.futuresRecords">Buchungen, ohne Haltefrist, getrennt von § 23.</ng-container>
          </p>
        </section>
      </div>

      <section class="panel downloads">
        <h2 i18n="@@report.download">Report herunterladen</h2>
        <p class="sub" i18n="@@report.downloadSub">
          Das PDF enthält alles für die Steuererklärung: Zusammenfassung zum Eintragen, Einzelaufstellung, Bestand und Protokoll. Bewahre es als Beleg auf.
        </p>
        <div class="row">
          <a matButton="filled" [href]="reportUrl('pdf')" download data-testid="pdf"><mat-icon>picture_as_pdf</mat-icon> PDF</a>
          <a matButton="outlined" [href]="reportUrl('xlsx')" download data-testid="xlsx"><mat-icon>table_view</mat-icon> Excel</a>
          <a matButton="outlined" [href]="reportUrl('csv')" download data-testid="csv"><mat-icon>description</mat-icon> <ng-container i18n="@@report.csv">CSV (Einzelaufstellung)</ng-container></a>
        </div>
      </section>

      <mat-expansion-panel class="block">
        <mat-expansion-panel-header>
          <mat-panel-title>
            <ng-container i18n="@@report.disposals">Einzelaufstellung der Verkäufe</ng-container>&nbsp;({{ report()?.rows?.length ?? 0 }})
          </mat-panel-title>
        </mat-expansion-panel-header>
        @if (report(); as rep) {
          @if (rep.rows.length === 0) {
            <p i18n="@@report.noDisposals">Keine Verkäufe in diesem Jahr.</p>
          } @else {
            <div class="table-wrap">
              <table class="data" data-testid="disposals">
                <thead>
                  <tr>
                    <th i18n="@@t.asset">Coin</th><th i18n="@@t.account">Konto</th><th class="num" i18n="@@t.qty">Menge</th>
                    <th i18n="@@t.acquired">Gekauft</th><th i18n="@@t.disposed">Verkauft</th><th class="num" i18n="@@t.days">Tage</th>
                    <th class="num" i18n="@@t.cost">Kosten €</th><th class="num" i18n="@@t.proceeds">Erlös €</th><th class="num" i18n="@@t.gain">Gewinn €</th>
                    <th i18n="@@t.taxable">Steuerpflichtig</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of rep.rows; track $index) {
                    <tr [class.free]="!row.taxable">
                      <td>{{ row.asset }}</td><td>{{ row.account }}</td><td class="num">{{ row.quantity | number: '1.0-8' }}</td>
                      <td>{{ row.acquired | date: 'dd.MM.yyyy' }}</td><td>{{ row.disposed | date: 'dd.MM.yyyy' }}</td><td class="num">{{ row.holdingDays }}</td>
                      <td class="num">{{ row.costEur | number: '1.2-2' }}</td><td class="num">{{ row.proceedsEur | number: '1.2-2' }}</td>
                      <td class="num">{{ row.gainEur | number: '1.2-2' }}</td>
                      <td>{{ row.taxable ? 'ja' : 'nein (Haltefrist)' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        }
      </mat-expansion-panel>
    }

    <mat-expansion-panel class="block">
      <mat-expansion-panel-header>
        <mat-panel-title i18n="@@report.extra">Zusatzangaben (optional)</mat-panel-title>
        <mat-panel-description i18n="@@report.extraDesc">Verlustvortrag, andere Verkäufe, Name, Reform</mat-panel-description>
      </mat-expansion-panel-header>
      <form class="row" (ngSubmit)="run()">
        <mat-form-field>
          <mat-label i18n="@@report.loss">Verlustvortrag aus dem Vorjahr (€)</mat-label>
          <input matInput type="number" name="loss" [ngModel]="lossCarry()" (ngModelChange)="lossCarry.set($event)" min="0" step="0.01" />
        </mat-form-field>
        <mat-form-field>
          <mat-label i18n="@@report.other">Andere private Verkäufe, z. B. Gold (€)</mat-label>
          <input matInput type="number" name="other" [ngModel]="otherSales()" (ngModelChange)="otherSales.set($event)" step="0.01" />
        </mat-form-field>
        <mat-form-field>
          <mat-label i18n="@@report.name">Dein Name für das Deckblatt</mat-label>
          <input matInput name="taxpayer" [ngModel]="taxpayerName()" (ngModelChange)="taxpayerName.set($event)" autocomplete="name" />
        </mat-form-field>
        <mat-checkbox name="reform" [ngModel]="reform()" (ngModelChange)="reform.set($event)" i18n="@@report.reform">
          Reform-Entwurf 2027 anwenden (noch nicht beschlossen)
        </mat-checkbox>
        <button matButton="filled" type="submit" [disabled]="busy()" data-testid="run" i18n="@@report.recalc">Neu berechnen</button>
      </form>
    </mat-expansion-panel>

    @if (result(); as r) {
      <p class="muted meta">
        <ng-container i18n="@@report.rules">Regelsatz</ng-container> {{ r.ruleSet }} ·
        <ng-container i18n="@@report.hash">Prüfsumme</ng-container> {{ r.inputHash.slice(0, 12) }} · {{ r.createdAtUtc | date: 'dd.MM.yyyy HH:mm' }}
        @if (r.diffToPrevious && r.diffToPrevious.length > 0) {
          · <span data-testid="diff">{{ r.diffToPrevious.length }} <ng-container i18n="@@report.changes">Änderungen seit der letzten Berechnung</ng-container></span>
        }
      </p>
    }
  `,
  styles: `
    .years { display: flex; flex-wrap: wrap; gap: 8px; margin-bottom: 16px; }
    .year {
      padding: 10px 22px; border-radius: 999px; border: 1.5px solid var(--mat-sys-outline-variant);
      background: var(--mat-sys-surface-container); color: inherit; font: var(--mat-sys-title-medium); cursor: pointer;
    }
    .year.selected { background: var(--mat-sys-primary); border-color: var(--mat-sys-primary); color: var(--mat-sys-on-primary); }
    .progress { margin-bottom: 16px; }
    .tiles { display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 16px; margin-bottom: 16px; }
    .tile { background: var(--mat-sys-surface-container); border-radius: 16px; padding: 20px 24px; }
    .tile h2 { font: var(--mat-sys-title-medium); margin: 0; }
    .small { font: var(--mat-sys-body-small); }
    .big { font: var(--mat-sys-display-small); margin-top: 16px; font-variant-numeric: tabular-nums; }
    .explain { margin: 12px 0 0; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-medium); }
    .downloads a mat-icon { margin-right: 4px; }
    .block { margin-bottom: 16px; }
    tr.free { color: var(--mat-sys-on-surface-variant); }
    .meta { font: var(--mat-sys-body-small); }
  `,
})
export class OverviewPage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  private readonly route = inject(ActivatedRoute);

  protected readonly year = signal<number | null>(null);
  protected readonly lossCarry = signal(0);
  protected readonly otherSales = signal(0);
  protected readonly reform = signal(false);
  protected readonly taxpayerName = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<TaxRunResult | null>(null);
  protected readonly report = signal<DisposalReport | null>(null);

  /** Jahre mit Buchungen; ohne Daten das Vorjahr, damit die Seite nicht leer ist. */
  protected readonly years = computed(() => {
    const y = this.store.overview()?.years ?? [];
    return y.length > 0 ? y : [new Date().getFullYear() - 1];
  });

  constructor() {
    this.store.refresh();
    const requested = Number(this.route.snapshot.queryParamMap.get('jahr'));
    if (requested > 2000) this.select(requested);

    // Ohne Jahr in der Adresse: das jüngste Jahr mit Daten, sobald die Übersicht da ist.
    effect(() => {
      const years = this.store.overview()?.years;
      if (years?.length && untracked(() => this.year()) === null) untracked(() => this.select(years[years.length - 1]));
    });
  }

  protected select(year: number): void {
    this.year.set(year);
    this.run();
  }

  protected reportUrl(format: 'pdf' | 'xlsx' | 'csv'): string {
    return this.api.reportUrl(this.result()?.year ?? this.year() ?? new Date().getFullYear() - 1, format, this.taxpayerName(), this.reform());
  }

  protected run(): void {
    const year = this.year();
    if (year === null) return;
    this.busy.set(true);
    this.error.set(null);
    this.api
      .runTax({
        year,
        applyReform2027: this.reform(),
        lossCarryForwardInEur: this.lossCarry() || 0,
        otherPrivateSalesGainEur: this.otherSales() || 0,
      })
      .subscribe({
        next: (result) => {
          this.result.set(result);
          this.api.disposals(result.year, this.reform()).subscribe({
            next: (report) => this.report.set(report),
            error: (e: unknown) => this.error.set(errorMessage(e)),
          });
          this.busy.set(false);
        },
        error: (e: unknown) => {
          this.error.set(errorMessage(e));
          this.busy.set(false);
        },
      });
  }
}
