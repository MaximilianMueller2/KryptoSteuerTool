import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../api/ks-api';
import { OverviewStore } from '../../api/overview-store';
import { EcbImportResult, ReviewItem } from '../../api/models';
import { FilingDraft } from '../filing-draft';

/** Schritt 3: Euro-Kurse. Prüft, ob für das Jahr Kurse fehlen, und lädt sie (EZB) oder nimmt sie von Hand auf. */
@Component({
  selector: 'ks-prices-step',
  imports: [FormsModule, MatButtonModule, MatExpansionModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule],
  template: `
    <p class="lead" i18n="@@pricesStep.lead">
      Steuerlich zählt der Euro-Wert. Trade Republic liefert ihn mit; Bitget rechnet in USDT, dafür nutzt die App den offiziellen Dollar-Kurs der EZB.
      Fehlende Kurse werden nie als 0 € angenommen.
    </p>

    @if (missing() === null) {
      <mat-progress-bar mode="indeterminate" />
    } @else if (missing()!.length > 0) {
      <div class="banner warn" data-testid="missing"><mat-icon>warning</mat-icon>
        <span class="grow"><ng-container i18n="@@pricesStep.missing">Für {{ draft.year() }} fehlen Euro-Kurse:</ng-container>
          @for (m of missing(); track m.id) { <span class="detail">{{ m.message }}</span> }
        </span>
      </div>
    } @else {
      <div class="banner ok" data-testid="complete"><mat-icon>check_circle</mat-icon>
        <span class="grow" i18n="@@pricesStep.ok">Alle Euro-Kurse für {{ draft.year() }} sind vorhanden. Du kannst weitergehen.</span>
      </div>
    }

    <div class="row">
      <button [matButton]="missing()?.length ? 'filled' : 'outlined'" type="button" [disabled]="busy()" (click)="fetch()" data-testid="fetch">
        <mat-icon>download</mat-icon> <ng-container i18n="@@pricesStep.fetch">EZB-Kurse laden bzw. aktualisieren</ng-container>
      </button>
      @if (result(); as r) {
        <span data-testid="result"><mat-icon class="inline">check</mat-icon> {{ r.rates }} <ng-container i18n="@@pricesStep.rates">Tageskurse geladen</ng-container></span>
      }
    </div>
    @if (busy()) { <mat-progress-bar mode="indeterminate" class="progress" /> }
    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    <mat-expansion-panel class="more">
      <mat-expansion-panel-header><mat-panel-title i18n="@@pricesStep.offline">Ohne Internet: EZB-Datei hochladen</mat-panel-title></mat-expansion-panel-header>
      <p class="muted" i18n="@@pricesStep.uploadHint">Die Datei eurofxref-hist.zip (oder .csv) von der Website der EZB herunterladen und hier auswählen.</p>
      <input type="file" data-testid="file" accept=".csv,.zip" (change)="upload($event)" />
    </mat-expansion-panel>

    <mat-expansion-panel class="more">
      <mat-expansion-panel-header><mat-panel-title i18n="@@pricesStep.manual">Einzelnen Kurs von Hand eintragen</mat-panel-title></mat-expansion-panel-header>
      <p class="muted" i18n="@@pricesStep.manualHint">Für Coins ohne Kurs. Gib die Quelle an, damit der Kurs im Bericht nachvollziehbar bleibt.</p>
      <form class="row" (ngSubmit)="saveManual()">
        <mat-form-field subscriptSizing="dynamic">
          <mat-label i18n="@@pricesStep.symbol">Symbol, z. B. SOL</mat-label>
          <input matInput name="symbol" [ngModel]="symbol()" (ngModelChange)="symbol.set($event)" data-testid="symbol" />
        </mat-form-field>
        <mat-form-field subscriptSizing="dynamic">
          <mat-label i18n="@@pricesStep.at">Zeitpunkt (UTC)</mat-label>
          <input matInput type="datetime-local" name="at" [ngModel]="at()" (ngModelChange)="at.set($event)" data-testid="at" />
        </mat-form-field>
        <mat-form-field subscriptSizing="dynamic">
          <mat-label i18n="@@pricesStep.eur">Kurs in EUR</mat-label>
          <input matInput type="number" min="0" step="any" name="eur" [ngModel]="eurPrice()" (ngModelChange)="eurPrice.set($event)" data-testid="eur" />
        </mat-form-field>
        <mat-form-field subscriptSizing="dynamic">
          <mat-label i18n="@@pricesStep.source">Quelle</mat-label>
          <input matInput name="source" [ngModel]="source()" (ngModelChange)="source.set($event)" data-testid="source" />
        </mat-form-field>
        <button matButton="filled" type="submit" [disabled]="busy() || !manualValid()" data-testid="save-manual" i18n="@@pricesStep.save">Kurs speichern</button>
      </form>
      @if (manualSaved(); as m) {
        <div class="banner ok saved" data-testid="manual-saved"><mat-icon>check_circle</mat-icon>
          <span class="grow"><ng-container i18n="@@pricesStep.saved">Kurs gespeichert:</ng-container> {{ m }}</span>
        </div>
      }
    </mat-expansion-panel>
  `,
  styles: `
    .lead { margin: 0 0 16px; }
    .detail { display: block; font: var(--mat-sys-body-small); margin-top: 4px; }
    .progress { margin-top: 12px; }
    .more { margin-top: 16px; }
    .inline { vertical-align: middle; font-size: 18px; width: 18px; height: 18px; color: #66bb6a; }
    .banner { margin-bottom: 16px; }
    .saved { margin: 12px 0 0; }
  `,
})
export class PricesStep {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  protected readonly draft = inject(FilingDraft);

  /** Wird gesetzt, wenn der Schritt sichtbar wird; dann werden die fehlenden Kurse für das Jahr geprüft. */
  readonly active = input(false);

  protected readonly missing = signal<ReviewItem[] | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<EcbImportResult | null>(null);
  protected readonly symbol = signal('');
  protected readonly at = signal('');
  protected readonly eurPrice = signal<number | null>(null);
  protected readonly source = signal('');
  protected readonly manualSaved = signal<string | null>(null);

  constructor() {
    effect(() => {
      if (this.active()) {
        this.draft.year();
        untracked(() => this.check());
      }
    });
  }

  private check(): void {
    this.api.review(this.draft.year()).subscribe({
      next: (list) => this.missing.set(list.open.filter((i) => i.kind === 'MissingPrice')),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected manualValid(): boolean {
    return !!this.symbol().trim() && !!this.at() && (this.eurPrice() ?? 0) > 0;
  }

  protected fetch(): void {
    this.handle(this.api.fetchEcb());
  }

  protected upload(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) this.handle(this.api.uploadEcb(file));
  }

  protected saveManual(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api
      .setManualPrice({ symbol: this.symbol().trim(), at: new Date(this.at() + 'Z').toISOString(), eurPrice: this.eurPrice() as number, source: this.source().trim() || null })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.manualSaved.set(`${this.symbol().trim().toUpperCase()} ${this.eurPrice()} € (${this.at().replace('T', ' ')} UTC)`);
          this.symbol.set('');
          this.eurPrice.set(null);
          this.check();
          this.store.refresh();
        },
        error: (e: unknown) => {
          this.error.set(errorMessage(e));
          this.busy.set(false);
        },
      });
  }

  private handle(request: ReturnType<KsApi['fetchEcb']>): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (r) => {
        this.result.set(r);
        this.busy.set(false);
        this.check();
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
