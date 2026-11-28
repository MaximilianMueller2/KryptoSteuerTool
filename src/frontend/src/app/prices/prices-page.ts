import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { EcbImportResult } from '../api/models';

@Component({
  selector: 'ks-prices-page',
  imports: [DatePipe, FormsModule, RouterLink, MatButtonModule, MatExpansionModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule],
  template: `
    <div class="page-head">
      <div class="step-no" i18n="@@prices.step">Schritt 2</div>
      <h1 i18n="@@prices.title">Euro-Kurse laden</h1>
      <p i18n="@@prices.lead">
        Steuerlich zählt der Euro-Wert. Bitget rechnet in USDT; dafür braucht die App den offiziellen Dollar-Kurs der Europäischen Zentralbank (EZB).
        Trade Republic liefert schon Euro-Werte. Fehlende Kurse werden nie als 0 € angenommen.
      </p>
    </div>

    @if (store.overview(); as o) {
      @if (o.missingPrices > 0) {
        <div class="banner warn" data-testid="missing"><mat-icon>warning</mat-icon>
          <span class="grow" i18n="@@prices.missing">Für einige Buchungen fehlen Euro-Kurse. Lade die EZB-Kurse, dann ist dieser Schritt erledigt.</span>
        </div>
      } @else if (o.ecbRatesUntil) {
        <div class="banner ok" data-testid="complete"><mat-icon>check_circle</mat-icon>
          <span class="grow"><ng-container i18n="@@prices.complete">Alle benötigten Kurse sind da. EZB-Kurse bis</ng-container> {{ o.ecbRatesUntil | date: 'dd.MM.yyyy' }}.</span>
          <a matButton routerLink="/pruefung" i18n="@@prices.next">Weiter zu Schritt 3</a>
        </div>
      } @else if (o.transactions > 0) {
        <div class="banner ok" data-testid="not-needed"><mat-icon>check_circle</mat-icon>
          <span class="grow" i18n="@@prices.notNeeded">Im Moment nicht nötig: Alle Buchungen haben Euro-Werte.</span>
          <a matButton routerLink="/pruefung" i18n="@@prices.next2">Weiter zu Schritt 3</a>
        </div>
      }
    }

    <section class="panel">
      <h2 i18n="@@prices.ecbTitle">EZB-Kurse holen</h2>
      <p class="sub" i18n="@@prices.ecbSub">Ein Klick lädt alle Tageskurse seit 1999. Später einfach erneut klicken, um neue Tage zu ergänzen.</p>
      <button matButton="filled" type="button" [disabled]="busy()" (click)="fetch()" data-testid="fetch">
        <mat-icon>download</mat-icon> <ng-container i18n="@@prices.fetch">EZB-Kurse jetzt laden</ng-container>
      </button>
      @if (busy()) { <mat-progress-bar mode="indeterminate" class="progress" /> }

      @if (result(); as r) {
        <div class="banner ok result" data-testid="result"><mat-icon>check_circle</mat-icon>
          <span class="grow">{{ r.rates }} <ng-container i18n="@@prices.rates">Tageskurse gelesen</ng-container>, {{ r.pricesStored }}
            <ng-container i18n="@@prices.stored">neu gespeichert für</ng-container> {{ r.assets.join(', ') || '–' }}.</span>
        </div>
        @if (r.warning) { <div class="banner warn"><mat-icon>warning</mat-icon><span class="grow">{{ r.warning }}</span></div> }
      }
      @if (error(); as e) {
        <div class="banner error result" role="alert" data-testid="error"><mat-icon>error</mat-icon>
          <span class="grow">{{ e }}</span>
        </div>
      }

      <mat-expansion-panel class="more">
        <mat-expansion-panel-header><mat-panel-title i18n="@@prices.offline">Ohne Internet: Datei hochladen</mat-panel-title></mat-expansion-panel-header>
        <p class="muted" i18n="@@prices.uploadHint">Die Datei eurofxref-hist.zip (oder .csv) von der Website der EZB herunterladen und hier auswählen.</p>
        <input type="file" data-testid="file" accept=".csv,.zip" (change)="upload($event)" />
      </mat-expansion-panel>

      <mat-expansion-panel class="more">
        <mat-expansion-panel-header><mat-panel-title i18n="@@prices.manual">Einzelnen Kurs von Hand eintragen</mat-panel-title></mat-expansion-panel-header>
        <p class="muted" i18n="@@prices.manualHint">
          Für Coins ohne Kurs (Befund „Kurs fehlt“). Das Asset muss schon importiert sein; gib die Quelle an, damit der Kurs im Bericht nachvollziehbar bleibt.
        </p>
        <form class="row" (ngSubmit)="saveManual()">
          <mat-form-field>
            <mat-label i18n="@@prices.symbol">Symbol, z. B. SOL</mat-label>
            <input matInput name="symbol" [ngModel]="symbol()" (ngModelChange)="symbol.set($event)" data-testid="symbol" />
          </mat-form-field>
          <mat-form-field>
            <mat-label i18n="@@prices.at">Zeitpunkt (UTC)</mat-label>
            <input matInput type="datetime-local" name="at" [ngModel]="at()" (ngModelChange)="at.set($event)" data-testid="at" />
          </mat-form-field>
          <mat-form-field>
            <mat-label i18n="@@prices.eur">Kurs in EUR</mat-label>
            <input matInput type="number" min="0" step="any" name="eur" [ngModel]="eurPrice()" (ngModelChange)="eurPrice.set($event)" data-testid="eur" />
          </mat-form-field>
          <mat-form-field>
            <mat-label i18n="@@prices.source">Quelle, z. B. CoinGecko</mat-label>
            <input matInput name="source" [ngModel]="source()" (ngModelChange)="source.set($event)" data-testid="source" />
          </mat-form-field>
          <button matButton="filled" type="submit" [disabled]="busy() || !manualValid()" data-testid="save-manual" i18n="@@prices.save">Kurs speichern</button>
        </form>
        @if (manualSaved()) {
          <div class="banner ok" data-testid="manual-saved"><mat-icon>check_circle</mat-icon>
            <span class="grow" i18n="@@prices.saved">Kurs gespeichert.</span>
          </div>
        }
      </mat-expansion-panel>
    </section>
  `,
  styles: `
    .progress { margin-top: 12px; }
    .result { margin-top: 16px; }
    .more { margin-top: 16px; }
  `,
})
export class PricesPage {
  private readonly api = inject(KsApi);
  protected readonly store = inject(OverviewStore);

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<EcbImportResult | null>(null);
  protected readonly symbol = signal('');
  protected readonly at = signal('');
  protected readonly eurPrice = signal<number | null>(null);
  protected readonly source = signal('');
  protected readonly manualSaved = signal(false);

  constructor() {
    this.store.refresh();
  }

  protected manualValid(): boolean {
    return !!this.symbol().trim() && !!this.at() && (this.eurPrice() ?? 0) > 0;
  }

  protected saveManual(): void {
    this.busy.set(true);
    this.error.set(null);
    this.manualSaved.set(false);
    this.api
      .setManualPrice({
        symbol: this.symbol().trim(),
        at: new Date(this.at() + 'Z').toISOString(),
        eurPrice: this.eurPrice() as number,
        source: this.source().trim() || null,
      })
      .subscribe({
        next: () => {
          this.manualSaved.set(true);
          this.busy.set(false);
          this.store.refresh();
        },
        error: (e: unknown) => {
          this.error.set(errorMessage(e));
          this.busy.set(false);
        },
      });
  }

  protected fetch(): void {
    this.handle(this.api.fetchEcb());
  }

  protected upload(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) this.handle(this.api.uploadEcb(file));
  }

  private handle(request: ReturnType<KsApi['fetchEcb']>): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (result) => {
        this.result.set(result);
        this.busy.set(false);
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
