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
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { ReturnArea, ReturnCheck, ReturnInputs, TaxReturnView } from '../../../core/api/models';
import { AREAS, AREA_ORDER, GROUPS, InputGroup, InputKey } from '../catalog';
import { AmountField } from './amount-field/amount-field';
import { ElsterLines } from './elster-lines/elster-lines';

/** Eine Steuererklärung: Bereiche wählen, wenige Zahlen eintragen, Ergebnis ansehen, Werte nach Mein ELSTER übertragen. Speichert von selbst. */
@Component({
  selector: 'ks-return-page',
  imports: [
    DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, MatSlideToggleModule, MatStepperModule, AmountField, ElsterLines,
  ],
  templateUrl: './return-page.html',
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
