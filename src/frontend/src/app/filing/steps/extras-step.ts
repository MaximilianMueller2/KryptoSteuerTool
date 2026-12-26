import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../../api/ks-api';
import { OverviewStore } from '../../api/overview-store';
import { AccountStats, LossCarryResult } from '../../api/models';
import { providerOf } from '../../accounts/account-catalog';
import { FilingDraft } from '../filing-draft';

/** Schritt 3: Angaben, die nicht aus den Importen kommen (alle optional), und fehlende Kennungen fürs Kontenverzeichnis. */
@Component({
  selector: 'ks-extras-step',
  imports: [DecimalPipe, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <p class="lead" i18n="@@extrasStep.lead">Alles freiwillig. Trifft nichts zu, geh einfach weiter.</p>
    <div class="fields">
      <mat-form-field subscriptSizing="dynamic">
        <mat-label i18n="@@extrasStep.name">Dein Name</mat-label>
        <input matInput name="taxpayer" autocomplete="name" [ngModel]="draft.taxpayerName()" (ngModelChange)="draft.taxpayerName.set($event)" data-testid="name" />
        <mat-hint i18n="@@extrasStep.nameHint">Steht auf dem Deckblatt für das Finanzamt.</mat-hint>
      </mat-form-field>
      <mat-form-field subscriptSizing="dynamic">
        <mat-label i18n="@@extrasStep.loss">Krypto-Verluste aus Vorjahren (€)</mat-label>
        <input matInput type="number" min="0" step="0.01" name="loss" [ngModel]="draft.lossCarry()" (ngModelChange)="editLoss($event)" data-testid="loss" />
        <mat-hint i18n="@@extrasStep.lossHint">Zählt nur, wenn du vom Finanzamt einen Bescheid über einen Verlustvortrag (private Veräußerungsgeschäfte) hast.</mat-hint>
      </mat-form-field>
      @if (auto(); as a) {
        <div class="auto" data-testid="loss-auto">
          @if (a.years.length === 0) {
            <span i18n="@@extrasStep.lossNoData">Aus früheren Jahren sind keine Daten da.</span>
          } @else {
            <span>
              <ng-container i18n="@@extrasStep.lossAuto">Laut deinen Daten für</ng-container> {{ a.firstDataYear === a.year - 1 ? a.firstDataYear : a.firstDataYear + ' bis ' + (a.year - 1) }}:
              <strong data-testid="loss-auto-value">{{ a.carryInEur | number: '1.2-2' }} €</strong>.
              <ng-container i18n="@@extrasStep.lossBinding">Steht im Bescheid etwas anderes, gilt der Bescheid.</ng-container>
            </span>
            <details>
              <summary i18n="@@extrasStep.lossDetails">So gerechnet</summary>
              <ul class="years">
                @for (y of a.years; track y.year) {
                  <li [attr.data-testid]="'loss-year-' + y.year">
                    {{ y.year }}:
                    <ng-container i18n="@@extrasStep.lossYear">Ergebnis {{ y.totalGainEur | number: '1.2-2' }} €, Vortrag am Jahresende {{ y.carryOutEur | number: '1.2-2' }} €</ng-container>
                    @if (y.usedEur > 0) { <ng-container i18n="@@extrasStep.lossUsed">(verrechnet {{ y.usedEur | number: '1.2-2' }} €)</ng-container> }
                    @if (y.fromFiling) { <ng-container i18n="@@extrasStep.lossFromFiling">(Vortrag zu Jahresbeginn aus deinem gespeicherten Krypto-Report)</ng-container> }
                  </li>
                }
              </ul>
            </details>
            @if (a.openFindings > 0) {
              <div class="banner warn" data-testid="loss-findings"><mat-icon>warning</mat-icon>
                <span class="grow" i18n="@@extrasStep.lossFindings">In den Vorjahren {{ a.openFindings === 1 ? 'ist noch 1 Punkt' : 'sind noch ' + a.openFindings + ' Punkte' }} offen; der Wert kann sich ändern.</span>
              </div>
            }
            @if (differs()) {
              <button matButton type="button" (click)="applyAuto()" data-testid="loss-apply" i18n="@@extrasStep.lossApply">Berechneten Wert übernehmen</button>
            }
          }
        </div>
      }
      <mat-form-field subscriptSizing="dynamic">
        <mat-label i18n="@@extrasStep.other">Andere private Verkäufe (€)</mat-label>
        <input matInput type="number" step="0.01" name="other" [ngModel]="draft.otherSales()" (ngModelChange)="draft.otherSales.set($event)" data-testid="other" />
        <mat-hint i18n="@@extrasStep.otherHint">Gewinn oder Verlust, wenn du z. B. Gold innerhalb eines Jahres wieder verkauft hast.</mat-hint>
      </mat-form-field>
      <mat-form-field subscriptSizing="dynamic">
        <mat-label i18n="@@extrasStep.expenses">Kosten für Staking und Co. (€)</mat-label>
        <input matInput type="number" min="0" step="0.01" name="expenses" [ngModel]="draft.section22Expenses()" (ngModelChange)="draft.section22Expenses.set($event)" data-testid="expenses" />
        <mat-hint i18n="@@extrasStep.expensesHint">Nur Kosten, die direkt mit diesen Erträgen zusammenhängen.</mat-hint>
      </mat-form-field>
      <mat-form-field subscriptSizing="dynamic">
        <mat-label i18n="@@extrasStep.label">Bezeichnung des Reports</mat-label>
        <input matInput name="label" [ngModel]="draft.label()" (ngModelChange)="draft.label.set($event)" [placeholder]="draft.effectiveLabel()" data-testid="label" />
        <mat-hint i18n="@@extrasStep.labelHint">Leer lassen für „{{ draft.effectiveLabel() }}“.</mat-hint>
      </mat-form-field>
      @if (draft.reformPossible()) {
        <mat-checkbox name="reform" [ngModel]="draft.reform()" (ngModelChange)="draft.reform.set($event)" data-testid="reform" i18n="@@extrasStep.reform">
          Mit dem Gesetzentwurf ab 2027 rechnen (noch nicht beschlossen, nur zur Vorschau)
        </mat-checkbox>
      }
    </div>

    @if (accounts().length) {
      <section class="ids">
        <h2 i18n="@@extrasStep.idsTitle">Welche Konten gehören dir?</h2>
        <p class="muted" data-testid="identifier-missing" i18n="@@extrasStep.idsLead">Mit Kundennummer oder Wallet-Adresse kann das Finanzamt diese Konten dir zuordnen.</p>
        @if (error(); as e) {
          <div class="banner error" role="alert" data-testid="identifier-error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
        }
        <div class="fields">
          @for (a of accounts(); track a.id) {
            <mat-form-field subscriptSizing="dynamic">
              <mat-label>{{ a.name }}</mat-label>
              <input matInput [name]="'id-' + a.id" [ngModel]="a.identifier ?? ''" #field (blur)="saveIdentifier(a, field.value)"
                [attr.data-testid]="'identifier-' + a.name" />
              <mat-hint>{{ identifierLabel(a) }}</mat-hint>
              @if (saved().includes(a.id)) {
                <mat-icon matSuffix class="ok" [attr.data-testid]="'identifier-saved-' + a.name">check_circle</mat-icon>
              }
            </mat-form-field>
          }
        </div>
      </section>
    }
  `,
  styles: `
    .lead { margin: 0 0 16px; }
    .fields { display: grid; gap: 20px; max-width: 640px; }
    .ids { margin-top: 32px; }
    .ids h2 { font: var(--mat-sys-title-large); margin: 0 0 4px; }
    .ids p { margin: 0 0 12px; max-width: 640px; }
    .ids .banner { margin-bottom: 12px; max-width: 640px; }
    .ok { color: var(--ks-ok); }
    .auto { margin-top: -8px; font: var(--mat-sys-body-medium); color: var(--mat-sys-on-surface-variant); display: grid; gap: 6px; justify-items: start; }
    .auto summary { cursor: pointer; }
    .auto strong { color: var(--mat-sys-on-surface); }
    .years { margin: 0; padding-left: 20px; }
  `,
})
export class ExtrasStep {
  protected readonly draft = inject(FilingDraft);
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);

  protected readonly saved = signal<string[]>([]);
  /** Konten mit Buchungen, denen die Kennung fehlt; gerade ausgefüllte bleiben stehen. */
  protected readonly accounts = computed<AccountStats[]>(() =>
    (this.store.overview()?.accountStats ?? []).filter((a) => a.transactions > 0 && (!a.identifier?.trim() || this.saved().includes(a.id))));
  protected readonly error = signal<string | null>(null);
  /** Aus den Vorjahren berechneter Verlustvortrag (Vorschlag). */
  protected readonly auto = signal<LossCarryResult | null>(null);
  protected readonly differs = computed(() => {
    const a = this.auto();
    return a !== null && Math.abs(round(a.carryInEur) - (Number(this.draft.lossCarry()) || 0)) >= 0.005;
  });

  constructor() {
    // Bei jedem Wechsel von Jahr oder Regelsatz neu berechnen; ein von Hand eingetragener Wert bleibt stehen.
    effect(() => {
      const request = { year: this.draft.year(), applyReform2027: this.draft.request().applyReform2027 };
      untracked(() =>
        this.api.lossCarry(request).subscribe({
          next: (r) => {
            if (r.year !== this.draft.year()) return;
            this.auto.set(r);
            if (!this.draft.lossCarryEdited()) this.draft.lossCarry.set(round(r.carryInEur));
          },
          error: () => this.auto.set(null),
        }),
      );
    });
  }

  protected identifierLabel(a: AccountStats): string {
    return providerOf(a.platform, a.type).identifierLabel;
  }

  protected editLoss(value: number): void {
    this.draft.lossCarry.set(value);
    this.draft.lossCarryEdited.set(true);
  }

  protected applyAuto(): void {
    const a = this.auto();
    if (!a) return;
    this.draft.lossCarry.set(round(a.carryInEur));
    this.draft.lossCarryEdited.set(false);
  }

  protected saveIdentifier(account: AccountStats, value: string): void {
    const identifier = value.trim();
    if (identifier === (account.identifier ?? '').trim()) return;
    this.error.set(null);
    this.api.updateAccount(account.id, { identifier }).subscribe({
      next: () => {
        this.saved.update((ids) => [...ids.filter((id) => id !== account.id), account.id]);
        this.store.refresh();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}

/** Auf Cent runden (Anzeige und Eingabefeld). */
function round(value: number): number {
  return Math.round(value * 100) / 100;
}
