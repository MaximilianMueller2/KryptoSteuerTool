import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { KsApi, errorMessage } from '../api/ks-api';
import { ReturnArea, ReturnCheck, ReturnInputs, TaxReturnView } from '../api/models';
import { AREAS, AREA_ORDER, GROUPS, InputGroup, InputKey } from './catalog';
import { AmountField } from './amount-field';
import { ElsterLines } from './elster-lines';

/** Eine Steuererklärung: Bereiche wählen, wenige Zahlen eintragen, Ergebnis ansehen, Werte nach Mein ELSTER übertragen. Speichert von selbst. */
@Component({
  selector: 'ks-return-page',
  imports: [
    DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, MatSlideToggleModule, MatStepperModule, AmountField, ElsterLines,
  ],
  template: `
    <div class="page-head">
      <a matButton routerLink="/steuererklaerung" class="back"><mat-icon>arrow_back</mat-icon> <ng-container i18n="@@return.back">Steuererklärung</ng-container></a>
      @if (view(); as v) {
        <h1 data-testid="title"><ng-container i18n="@@return.title">Steuererklärung {{ v.year }}</ng-container></h1>
        <p>{{ v.profileName }}</p>
      }
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (view(); as v) {
      <section class="result" [class.pay]="(v.estimate?.refund ?? 0) < 0" [class.none]="!v.estimate" data-testid="estimate" aria-live="polite">
        @if (v.estimate; as e) {
          <div class="grow">
            <span>{{ e.refund < 0 ? 'Voraussichtliche Nachzahlung' : 'Voraussichtliche Erstattung' }}</span>
            <strong>{{ abs(e.refund) | number: '1.0-0' }} €</strong>
          </div>
        } @else {
          <span class="grow">{{ v.estimateNote }}</span>
        }
        <span class="state muted" data-testid="state">{{ saving() ? 'speichert …' : 'gespeichert' }}</span>
      </section>
      @if (saving()) { <mat-progress-bar mode="indeterminate" class="bar" /> }

      <mat-stepper #stepper class="panel stepper" [orientation]="vertical() ? 'vertical' : 'horizontal'" labelPosition="bottom">
        <ng-template matStepperIcon="edit"><mat-icon>check</mat-icon></ng-template>

        <mat-step i18n-label="@@return.s1" label="Auswahl">
          <h2 i18n="@@return.areas">Was gehört in deine Steuererklärung?</h2>
          <p class="muted" i18n="@@return.areasLead">Bereiche mit Daten sind schon ausgewählt.</p>
          <div class="areas">
            @for (a of areas(); track a.area) {
              <button type="button" class="area" [class.on]="a.selected" [attr.aria-pressed]="a.selected" (click)="toggle(a.area)" [attr.data-testid]="'area-' + a.area">
                <mat-icon>{{ a.icon }}</mat-icon>
                <span class="grow"><strong>{{ a.title }}</strong><span class="muted">{{ a.summary }}</span></span>
                <mat-icon class="tick">{{ a.selected ? 'check_circle' : 'radio_button_unchecked' }}</mat-icon>
              </button>
            }
          </div>
          <div class="nav"><button matButton="filled" matStepperNext data-testid="next-1" i18n="@@return.next">Weiter</button></div>
        </mat-step>

        <mat-step i18n-label="@@return.s2" label="Angaben">
          <p class="muted lead" i18n="@@return.inputsLead">Klappe auf, was auf dich zutrifft, und lass den Rest leer. Gespeichert wird von selbst.</p>
          @for (g of groups(); track g.title) {
            <details class="group" [open]="$first" [attr.data-testid]="'group-' + g.area">
              <summary><span class="grow"><strong>{{ g.title }}</strong><span class="muted">{{ g.lead }}</span></span>
                @if (filled(g); as n) { <span class="chip ok" data-testid="filled">{{ n }} ausgefüllt</span> }
                <mat-icon>expand_more</mat-icon></summary>
              <div class="grid">
                @for (f of g.fields; track f.key) {
                  <ks-amount-field [field]="f" [value]="inputs()[f.key]" (changed)="set(f.key, $event)" />
                }
                @if (g.fields[0].key === 'commuteDays') {
                  <mat-slide-toggle [checked]="inputs().commuteByCar !== false" (change)="setCar($event.checked)" data-testid="in-commuteByCar" i18n="@@return.car">Ich fahre mit dem eigenen Auto</mat-slide-toggle>
                }
              </div>
            </details>
          }
          <div class="nav">
            <button matButton matStepperPrevious i18n="@@return.prev">Zurück</button>
            <button matButton="filled" matStepperNext data-testid="next-2" i18n="@@return.next2">Weiter</button>
          </div>
        </mat-step>

        <mat-step i18n-label="@@return.s3" label="Ergebnis">
          @for (c of v.checks; track c.text) {
            <div class="banner" [class]="tone(c)" [attr.data-testid]="'check-' + c.severity">
              <mat-icon>{{ c.severity === 'Error' ? 'error' : c.severity === 'Warning' ? 'warning' : 'info' }}</mat-icon>
              <span class="grow">{{ c.text }}</span>
              @switch (c.target) {
                @case ('profile') { <a matButton [routerLink]="['/steuererklaerung/profil', v.profileId]" i18n="@@return.toProfile">Zum Profil</a> }
                @case ('data') { <a matButton routerLink="/meldung/neu" [queryParams]="{ jahr: v.year, schritt: 'pruefen', zurueck: v.id }" data-testid="to-data" i18n="@@return.toData">Klären</a> }
                @case ('inputs') { <button matButton type="button" (click)="goTo(1)" i18n="@@return.toInputs">Zu den Angaben</button> }
                @case ('areas') { <button matButton type="button" (click)="goTo(0)" i18n="@@return.toAreas">Zur Auswahl</button> }
              }
            </div>
          }

          @if (v.estimate; as e) {
            <h2 i18n="@@return.calc">So setzt sich die Schätzung zusammen</h2>
            <table class="data" data-testid="breakdown">
              <tbody>
                <tr><td i18n="@@return.withheld">Schon gezahlte Steuern</td><td class="num">{{ e.withheld | number: '1.2-2' }} €</td></tr>
                <tr><td i18n="@@return.incomeTax">Einkommensteuer</td><td class="num">− {{ e.incomeTax | number: '1.2-2' }} €</td></tr>
                @if (e.capitalTax > 0) { <tr><td i18n="@@return.capitalTax">Steuer auf Kapitalerträge</td><td class="num">− {{ e.capitalTax | number: '1.2-2' }} €</td></tr> }
                @if (e.solidarity > 0) { <tr><td i18n="@@return.soli">Solidaritätszuschlag</td><td class="num">− {{ e.solidarity | number: '1.2-2' }} €</td></tr> }
                @if (e.churchTax > 0) { <tr><td i18n="@@return.church">Kirchensteuer</td><td class="num">− {{ e.churchTax | number: '1.2-2' }} €</td></tr> }
                <tr class="sum"><td>{{ e.refund < 0 ? 'Nachzahlung' : 'Erstattung' }}</td><td class="num">{{ abs(e.refund) | number: '1.2-2' }} €</td></tr>
              </tbody>
            </table>
            <p class="muted small">{{ v.estimateNote }}</p>
          }

          @if (v.benefits.length) {
            <h2 i18n="@@return.benefits">Das nutzt die App für dich</h2>
            <ul class="benefits" data-testid="benefits">
              @for (b of v.benefits; track b.title) {
                <li><mat-icon>task_alt</mat-icon><span class="grow"><strong>{{ b.title }}</strong><span class="muted">{{ b.text }} {{ b.legalBasis }}</span></span>
                  @if (b.effectEur) { <span class="plus">+{{ b.effectEur | number: '1.0-0' }} €</span> }</li>
              }
            </ul>
          }
          @if (v.ideas.length) {
            <h2 i18n="@@return.ideas">Da geht vielleicht noch mehr</h2>
            <ul class="benefits" data-testid="ideas">
              @for (i of v.ideas; track i) { <li><mat-icon>lightbulb</mat-icon><span class="grow">{{ i }}</span></li> }
            </ul>
          }
          <div class="nav">
            <button matButton matStepperPrevious i18n="@@return.prev2">Zurück</button>
            <button matButton="filled" matStepperNext data-testid="next-3" i18n="@@return.next3">Weiter zur Abgabe</button>
          </div>
        </mat-step>

        <mat-step i18n-label="@@return.s4" label="Abgabe">
          <div class="banner" [class]="v.deadline.mandatoryPassed ? 'warn' : 'info'" data-testid="deadline"><mat-icon>event</mat-icon>
            <span class="grow">{{ v.deadline.reason }}
              @if (v.deadline.mandatoryPassed) {
                <ng-container i18n="@@return.late">Du musst dann abgeben, und die Frist ist am {{ v.deadline.mandatory | date: 'dd.MM.yyyy' }} abgelaufen. Gib möglichst bald ab, das Finanzamt kann einen Verspätungszuschlag verlangen.</ng-container>
              } @else if (v.deadline.likelyMandatory) {
                <ng-container i18n="@@return.due">Abgabe bis {{ v.deadline.mandatory | date: 'dd.MM.yyyy' }}.</ng-container>
              } @else {
                <ng-container i18n="@@return.voluntary">Du hast bis {{ v.deadline.voluntary | date: 'dd.MM.yyyy' }} Zeit.</ng-container>
              }
            </span>
          </div>

          <h2 i18n="@@return.elster">Nach Mein ELSTER übertragen</h2>
          <ol class="how">
            <li i18n="@@return.how1">Mein ELSTER öffnen, anmelden und „Einkommensteuererklärung unbeschränkte Steuerpflicht“ für {{ v.year }} wählen.</li>
            <li i18n="@@return.how2">Bescheinigungen übernehmen: Lohn und Versicherungen sind dann schon ausgefüllt.</li>
            <li i18n="@@return.how3">Die übrigen Werte unten kopieren und einfügen, dann in Mein ELSTER prüfen und absenden.</li>
          </ol>
          <div class="row">
            <a matButton="filled" href="https://www.elster.de/eportal/start" target="_blank" rel="noopener" data-testid="elster"><mat-icon>open_in_new</mat-icon> Mein ELSTER</a>
            <a matButton="outlined" [href]="'/api/tax-returns/' + v.id + '/pdf'" download data-testid="pdf"><mat-icon>picture_as_pdf</mat-icon> <ng-container i18n="@@return.pdf">Ausfüllhilfe als PDF</ng-container></a>
          </div>
          <p class="muted small" data-testid="no-direct" i18n="@@return.noDirect">Direkt absenden kann die App noch nicht. Dafür verlangt ELSTER, dass sie als Steuersoftware mit eigener Hersteller-ID registriert ist.</p>
          @if (!v.linesVerified) {
            <div class="banner info" data-testid="no-lines"><mat-icon>info</mat-icon><span class="grow" i18n="@@return.noLines">Die Zeilennummern für {{ v.year }} fehlen noch. Suche in Mein ELSTER nach den Feldnamen.</span></div>
          }
          <ks-elster-lines [forms]="v.forms" />

          @if (hasCrypto()) {
            <h2 i18n="@@return.docs">Nachweise für Krypto</h2>
            <p class="muted" i18n="@@return.docsLead">Reiche den Steuerreport (PDF) aus dem Paket in Mein ELSTER als Beleg ein. Den Rest hebst du für Rückfragen auf.</p>
            @if (v.filingId) {
              <div class="row">
                <a matButton="tonal" [href]="'/api/tax/filings/' + v.filingId + '/zip'" download data-testid="zip"><mat-icon>folder_zip</mat-icon> <ng-container i18n="@@return.zip">Nachweise herunterladen</ng-container></a>
                <a matButton [routerLink]="['/meldung', v.filingId]" i18n="@@return.open">Ansehen</a>
              </div>
            } @else {
              <button matButton="tonal" type="button" (click)="documents()" [disabled]="busy() || saving()" data-testid="documents"><mat-icon>folder_zip</mat-icon> <ng-container i18n="@@return.make">Nachweise erstellen</ng-container></button>
            }
          }

          <div class="nav end">
            <button matButton class="danger" type="button" (click)="remove()" data-testid="delete"><mat-icon>delete</mat-icon> <ng-container i18n="@@return.delete">Löschen</ng-container></button>
            <span class="grow"></span>
            @if (v.submittedAtUtc) {
              <span class="muted" data-testid="submitted"><ng-container i18n="@@return.submittedAt">Abgegeben am</ng-container> {{ v.submittedAtUtc | date: 'dd.MM.yyyy' }}</span>
              <button matButton type="button" (click)="submitted(false)" i18n="@@return.undo">Zurücknehmen</button>
            } @else {
              <button matButton="filled" type="button" (click)="submitted(true)" data-testid="submit"><mat-icon>check</mat-icon> <ng-container i18n="@@return.mark">Als abgegeben markieren</ng-container></button>
            }
          </div>
        </mat-step>
      </mat-stepper>
    } @else if (!error()) {
      <mat-progress-bar mode="indeterminate" />
    }
  `,
  styleUrl: './return-page.scss',
})
export class ReturnPage {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  private readonly stepper = viewChild<MatStepper>('stepper');

  protected readonly vertical = toSignal(inject(BreakpointObserver).observe('(max-width: 800px)').pipe(map((s) => s.matches)), { initialValue: false });
  protected readonly view = signal<TaxReturnView | null>(null);
  protected readonly inputs = signal<ReturnInputs>({});
  private readonly chosen = signal<ReadonlySet<ReturnArea>>(new Set());
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly saving = signal(false);
  /** Während des Speicherns wurde weiter geändert: danach noch einmal speichern. */
  private again = false;

  protected readonly areas = computed(() =>
    AREA_ORDER.map((area) => ({ area, ...AREAS[area], selected: this.chosen().has(area), summary: this.view()?.areas.find((a) => a.area === area)?.summary ?? '' })));
  protected readonly groups = computed(() => GROUPS.filter((g) => this.chosen().has(g.area)));
  protected readonly hasCrypto = computed(() => (['CryptoSpot', 'CryptoIncome', 'Futures'] as ReturnArea[]).some((a) => this.chosen().has(a)));

  constructor() {
    this.api.taxReturn(this.id).subscribe({
      next: (v) => {
        this.inputs.set(v.inputs);
        this.chosen.set(new Set(v.areas.filter((a) => a.selected).map((a) => a.area)));
        this.view.set(v);
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected abs(value: number): number {
    return Math.abs(value);
  }

  protected tone(c: ReturnCheck): string {
    return c.severity === 'Error' ? 'error' : c.severity === 'Warning' ? 'warn' : 'info';
  }

  /** Wie viele Felder der Gruppe ausgefüllt sind (sichtbar, auch wenn sie zugeklappt ist). */
  protected filled(g: InputGroup): number {
    const inputs = this.inputs();
    return g.fields.filter((f) => inputs[f.key] !== null && inputs[f.key] !== undefined).length;
  }

  protected goTo(index: number): void {
    this.stepper()!.selectedIndex = index;
  }

  protected toggle(area: ReturnArea): void {
    const next = new Set(this.chosen());
    if (!next.delete(area)) next.add(area);
    if (next.size === 0) return;
    this.chosen.set(next);
    this.save();
  }

  protected set(key: InputKey, value: number | null): void {
    this.inputs.update((i) => ({ ...i, [key]: value }));
    this.save();
  }

  protected setCar(byCar: boolean): void {
    this.inputs.update((i) => ({ ...i, commuteByCar: byCar }));
    this.save();
  }

  private save(): void {
    if (this.saving()) {
      this.again = true;
      return;
    }
    this.again = false;
    this.saving.set(true);
    this.api.saveTaxReturn(this.id, [...this.chosen()], this.inputs()).subscribe({
      next: (v) => {
        this.error.set(null);
        this.view.set(v);
        this.saved();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.saved();
      },
    });
  }

  private saved(): void {
    this.saving.set(false);
    if (this.again) this.save();
  }

  protected documents(): void {
    this.busy.set(true);
    this.api.createTaxReturnDocuments(this.id).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.view.update((v) => v && { ...v, filingId: r.id });
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected submitted(value: boolean): void {
    this.api.markTaxReturnSubmitted(this.id, value).subscribe({ next: (v) => this.view.set(v), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected remove(): void {
    if (!confirm('Diese Steuererklärung mit allen Angaben löschen? Profil, Konten und Buchungen bleiben erhalten.')) return;
    this.api.deleteTaxReturn(this.id).subscribe({ next: () => void this.router.navigate(['/steuererklaerung']), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
