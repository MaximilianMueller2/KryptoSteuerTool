import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { finalize } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { namePage } from '../../../core/navigation/crumbs/page-name';
import { Alert } from '../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { ChoiceOption, ChoicePicker } from '../../../core/choice/choice';
import { StepFrame } from '../../../core/steps/step-frame/step-frame';
import { ProfileData, ProfileDetail, Receipt, ReturnArea, ReturnInputs, TaxReturnView } from '../../../core/api/models';
import { AREAS, AREA_ORDER, GROUPS } from '../catalog';
import { Situation, stepsFor, withoutReceipt } from '../questions';
import { AreaChoice, ReturnAreas } from './return-areas/return-areas';
import { CoupleChoice } from './couple-choice/couple-choice';
import { CoupleSwitch } from './couple-switch/couple-switch';
import { Interview } from './interview/interview';
import { ReturnHandover } from './return-handover/return-handover';
import { ReturnInputsForm } from './return-inputs/return-inputs';
import { ReturnResult } from './return-result/return-result';
import { WageDocuments } from './wage-documents/wage-documents';

/** Eine Steuererklärung: Fragen beantworten, Ergebnis ansehen, Werte nach Mein ELSTER übertragen. Speichert von selbst. */
@Component({
  selector: 'ks-return-page',
  imports: [
    Alert,
    DecimalPipe, MatButtonModule, MatIconModule, MatProgressBarModule, ChoicePicker, StepFrame,
    CoupleSwitch, CoupleChoice, Interview, ReturnAreas, WageDocuments, ReturnInputsForm, ReturnResult, ReturnHandover,
  ],
  templateUrl: './return-page.html',
  styleUrl: './return-page.scss',
})
export class ReturnPage {
  private readonly api = inject(KsApi);
  private readonly router = inject(Router);
  /** Wechselt beim Sprung zur anderen Person eines Paares; die Seite bleibt dabei dieselbe. */
  private id = '';
  private readonly interview = viewChild(Interview);

  /** Die drei Teile; man kann jederzeit springen, weil alles gespeichert ist. */
  protected readonly parts: ChoiceOption<number>[] = [{ id: 0, label: 'Fragen' }, { id: 1, label: 'Ergebnis' }, { id: 2, label: 'Abgabe' }];
  protected readonly part = signal(0);
  protected readonly view = signal<TaxReturnView | null>(null);
  protected readonly inputs = signal<ReturnInputs>({});
  protected readonly person = signal<ProfileDetail | null>(null);
  protected readonly receipts = signal<Receipt[]>([]);
  /** Alle Felder auf einer Seite statt einer Frage nach der anderen. */
  protected readonly allFields = signal(false);
  protected readonly chosen = signal<ReadonlySet<ReturnArea>>(new Set());
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly saving = signal(false);
  /** Während des Speicherns wurde weiter geändert: danach noch einmal speichern. */
  private again = false;

  protected readonly areas = computed<AreaChoice[]>(() =>
    AREA_ORDER.map((area) => ({ area, ...AREAS[area], selected: this.chosen().has(area), summary: this.view()?.areas.find((a) => a.area === area)?.summary ?? '' })));
  protected readonly groups = computed(() => GROUPS.filter((g) => this.chosen().has(g.area)));
  protected readonly married = computed(() => this.person()?.data.maritalStatus === 'married');
  protected readonly hasJob = computed(() => this.chosen().has('Employment'));
  /** Solange Abrechnungen fehlen, ist auch die Schätzung nur ein Zwischenstand. */
  protected readonly preliminary = computed(() => {
    const wages = this.view()?.wages;
    return this.hasJob() && !!wages?.documents.length && wages.missing.length > 0 && (this.inputs().grossWage ?? null) === null;
  });
  protected readonly hasCrypto = computed(() => (['CryptoSpot', 'CryptoIncome', 'Futures'] as ReturnArea[]).some((a) => this.chosen().has(a)));

  /** Ausgaben, zu denen noch kein Beleg aufgehoben ist. */
  protected readonly unproven = computed(() => {
    const [view, person] = [this.view(), this.person()];
    if (!view || !person) return [];
    const situation: Situation = { view, inputs: this.inputs(), areas: this.chosen(), profile: person.data };
    return withoutReceipt(stepsFor(situation, new Set()), situation, this.receipts()).map((q) => ({ id: q.id, short: q.short }));
  });

  constructor() {
    namePage(() => this.view() ? `${this.view()!.year} · ${this.view()!.profileName}` : null);
    inject(ActivatedRoute).paramMap.pipe(takeUntilDestroyed()).subscribe((p) => this.load(p.get('id')!));
  }

  private load(id: string): void {
    // Noch nicht gespeicherte Eingaben der bisherigen Person gehen vorher hinaus.
    if (this.again) this.api.saveTaxReturn(this.id, [...this.chosen()], this.inputs()).subscribe({ error: (e: unknown) => this.error.set(errorMessage(e)) });
    this.id = id;
    this.again = false;
    this.part.set(0);
    this.saving.set(false);
    this.view.set(null);
    this.person.set(null);
    this.receipts.set([]);
    this.api.receipts(id).subscribe({ next: (r) => { if (id === this.id) this.receipts.set(r); }, error: (e: unknown) => this.error.set(errorMessage(e)) });
    this.api.taxReturn(id).subscribe({
      next: (v) => {
        if (id !== this.id) return;
        this.inputs.set(v.inputs);
        this.chosen.set(new Set(v.areas.filter((a) => a.selected).map((a) => a.area)));
        this.view.set(v);
        this.api.taxProfile(v.profileId).subscribe({ next: (p) => { if (id === this.id) this.person.set(p); }, error: (e: unknown) => this.error.set(errorMessage(e)) });
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected readonly abs = Math.abs;
  /** Der Bescheid geht der eigenen Schätzung vor, sobald er da ist. */
  protected readonly assessed = computed(() => this.view()?.notice?.notice.result ?? null);
  /** Der Anzeigename beginnt mit dem Vornamen. */
  protected readonly firstName = computed(() => this.view()?.profileName.split(' ')[0] ?? '');

  protected goTo(index: number): void {
    this.part.set(index);
  }

  protected toggle(area: ReturnArea): void {
    const next = new Set(this.chosen());
    if (!next.delete(area)) next.add(area);
    if (next.size === 0) return;
    this.chosen.set(next);
    this.save();
  }

  protected change(values: Partial<ReturnInputs>): void {
    this.inputs.update((i) => ({ ...i, ...values }));
    this.save();
  }

  /** Eine Antwort der geführten Fragen. Private Ausgaben gehören dort immer dazu, sonst zählten sie nicht mit. */
  protected answered(values: Partial<ReturnInputs>): void {
    if (!this.chosen().has('Expenses')) this.chosen.update((c) => new Set([...c, 'Expenses' as ReturnArea]));
    this.change(values);
  }

  protected savedPerson(data: ProfileData): void {
    this.person.update((p) => p && { ...p, data });
  }

  /** Von einem Hinweis zur Frage, die ihn klärt. */
  protected ask(question: string): void {
    this.allFields.set(false);
    this.goTo(0);
    // Die Fragen stehen erst nach dem nächsten Zeichnen wieder da, wenn vorher alle Felder offen waren.
    setTimeout(() => this.interview()?.open(question));
  }

  private save(): void {
    if (this.saving()) {
      this.again = true;
      return;
    }
    this.again = false;
    this.saving.set(true);
    const id = this.id;
    this.api.saveTaxReturn(id, [...this.chosen()], this.inputs()).subscribe({
      next: (v) => {
        if (id !== this.id) return;
        this.error.set(null);
        this.view.set(v);
        this.saved();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        if (id === this.id) this.saved();
      },
    });
  }

  private saved(): void {
    this.saving.set(false);
    if (this.again) this.save();
  }

  /** Legt die Angaben der anderen Person für dasselbe Jahr an oder öffnet sie. */
  protected startPartner(): void {
    const v = this.view()!;
    if (v.couple!.partnerReturnId) {
      void this.router.navigate(['/steuererklaerung', v.couple!.partnerReturnId]);
      return;
    }
    this.busy.set(true);
    this.api.createTaxReturn(v.couple!.partnerProfileId, v.year).subscribe({
      next: (r) => {
        this.busy.set(false);
        void this.router.navigate(['/steuererklaerung', r.id]);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected assess(separate: boolean): void {
    this.busy.set(true);
    this.api.setAssessment(this.id, separate).subscribe({
      next: (v) => {
        this.busy.set(false);
        this.view.set(v);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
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

  protected transferred(form: string, done: boolean): void {
    this.api.markFormTransferred(this.id, form, done).subscribe({ next: (v) => this.view.set(v), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected reset(): void {
    if (!confirm('Alle Antworten dieser Steuererklärung leeren und von vorn beginnen? Profil, Lohnbelege, Belege, Konten und Buchungen bleiben erhalten.')) return;
    this.busy.set(true);
    this.api.resetTaxReturn(this.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.goTo(0);
        this.load(this.id);
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected send(): void {
    if (!confirm('Diese Steuererklärung jetzt ans Finanzamt senden? Danach lässt sie sich nur noch mit einer berichtigten Erklärung ändern.')) return;
    this.busy.set(true);
    this.api.sendTaxReturn(this.id).pipe(finalize(() => this.busy.set(false))).subscribe({ next: (v) => this.view.set(v), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected submitted(value: boolean): void {
    this.api.markTaxReturnSubmitted(this.id, value).subscribe({ next: (v) => this.view.set(v), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected remove(): void {
    if (!confirm('Diese Steuererklärung mit allen Angaben und den dazu aufgehobenen Belegen löschen? Profil, Lohnbelege, Konten und Buchungen bleiben erhalten.')) return;
    this.api.deleteTaxReturn(this.id).subscribe({ next: () => void this.router.navigate(['/steuererklaerung']), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
