import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, switchMap, tap } from 'rxjs';
import { Alert } from '../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { TaxReturnView, WageDocument, WageEntryEdit, WageMonthState, WageUploadResult, WageView } from '../../../../core/api/models';
import { MONTHS, monthList } from '../../catalog';
import { WageEntryForm } from './wage-entry-form/wage-entry-form';

const STATES: Record<WageMonthState, { icon: string; text: string }> = {
  Certificate: { icon: 'check', text: 'da' },
  Payslip: { icon: 'check', text: 'da' },
  Included: { icon: 'check', text: 'enthalten' },
  Missing: { icon: 'upload_file', text: 'fehlt' },
  NoJob: { icon: 'work_off', text: 'kein Job' },
  Later: { icon: 'schedule', text: 'später' },
};

/** Gehaltsabrechnungen hochladen: Welche Monate sind da, welche fehlen, was stand auf den Belegen? */
@Component({
  selector: 'ks-wage-documents',
  imports: [Alert, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, WageEntryForm],
  templateUrl: './wage-documents.html',
  styleUrl: './wage-documents.scss',
})
export class WageDocuments {
  private readonly api = inject(KsApi);

  readonly returnId = input.required<string>();
  readonly year = input.required<number>();
  readonly wages = input.required<WageView>();
  /** Monate, die der Nutzer als „ohne Job“ markiert hat. */
  readonly without = input.required<number[]>();
  readonly withoutChange = output<number[]>();
  readonly updated = output<TaxReturnView>();

  protected readonly busy = signal(false);
  protected readonly dragOver = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<WageUploadResult | null>(null);
  protected readonly editing = signal<string | null>(null);
  private files: File[] = [];

  protected readonly months = computed(() => this.wages().months.map((m) => ({ ...m, ...STATES[m.state], name: MONTHS[m.month - 1] })));
  protected readonly empty = computed(() => this.wages().documents.length === 0);
  protected readonly missing = computed(() => monthList(this.wages().missing));
  protected readonly yearOver = computed(() => !this.wages().months.some((m) => m.state === 'Later'));
  protected readonly added = computed(() => this.result()?.files.filter((f) => f.status === 'Added') ?? []);
  protected readonly problems = computed(() => this.result()?.files.filter((f) => f.status !== 'Added' && f.status !== 'Duplicate') ?? []);
  protected readonly known = computed(() => this.result()?.files.filter((f) => f.status === 'Duplicate').length ?? 0);
  protected readonly locked = computed(() => this.problems().some((f) => f.status === 'PasswordNeeded'));
  protected readonly documents = computed(() => this.wages().documents.map((d) => ({ ...d, title: this.title(d), state: this.state(d) })));
  protected readonly attention = computed(() => this.documents().filter((d) => d.state === 'review' || d.state === 'unread').length);

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
    this.upload(Array.from(event.dataTransfer?.files ?? []));
  }

  protected pick(event: Event): void {
    const box = event.target as HTMLInputElement;
    this.upload(Array.from(box.files ?? []));
    box.value = '';
  }

  private upload(files: File[]): void {
    if (files.length === 0 || this.busy()) return;
    this.files = files;
    this.send();
  }

  /** Mit Passwort noch einmal dieselben Dateien; schon gespeicherte erkennt die App wieder. */
  protected send(password = ''): void {
    this.run(this.api.uploadWageDocuments(this.returnId(), this.files, password).pipe(
      tap((r) => this.result.set(r)),
      switchMap(() => this.api.taxReturn(this.returnId())),
    ));
  }

  protected save(document: WageDocument, entries: WageEntryEdit[]): void {
    this.run(this.api.saveWageDocument(this.returnId(), document.id, entries), () => this.editing.set(null));
  }

  protected remove(document: WageDocument): void {
    if (!confirm(`„${document.fileName}“ entfernen? Die Beträge daraus zählen dann nicht mehr.`)) return;
    this.run(this.api.deleteWageDocument(this.returnId(), document.id));
  }

  private run(call: Observable<TaxReturnView>, done?: () => void): void {
    this.busy.set(true);
    this.error.set(null);
    call.subscribe({
      next: (v) => {
        this.busy.set(false);
        this.updated.emit(v);
        done?.();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  /** Fehlende Monate lassen sich als „ohne Job“ markieren und wieder zurücknehmen. */
  protected toggleMonth(month: number): void {
    const now = this.without();
    this.withoutChange.emit(now.includes(month) ? now.filter((m) => m !== month) : [...now, month].sort((a, b) => a - b));
  }

  protected fileUrl(document: WageDocument): string {
    return `/api/tax-returns/${this.returnId()}/wage-documents/${document.id}/file`;
  }

  /** Ein Foto zeigt der Browser selbst; PDF und TIFF öffnet der Nutzer über das Herunterladen. */
  protected picture(document: WageDocument): string | null {
    return /\.(jpe?g|png|webp)$/i.test(document.fileName) ? this.fileUrl(document) : null;
  }

  private title(d: WageDocument): string {
    if (d.entries.length === 0) return 'Nicht erkannt';
    const slips = d.entries.filter((e) => e.kind === 'Payslip' && e.year === this.year()).map((e) => e.fromMonth);
    const certificate = d.entries.find((e) => e.kind === 'Certificate' && e.year === this.year());
    const span = certificate && (certificate.fromMonth > 1 || certificate.toMonth < 12) ? ` ${MONTHS[certificate.fromMonth - 1]} bis ${MONTHS[certificate.toMonth - 1]}` : '';
    return [certificate ? `Lohnsteuerbescheinigung${span}` : '', slips.length > 0 ? `Abrechnung ${monthList([...new Set(slips)].sort((a, b) => a - b))}` : ''].filter(Boolean).join(', ');
  }

  private state(d: WageDocument): 'ok' | 'review' | 'unread' | 'spare' {
    if (!d.used) return 'spare';
    if (d.entries.length === 0) return 'unread';
    return d.entries.some((e) => e.needsReview || e.notes.some((n) => n.startsWith('Nicht erkannt'))) ? 'review' : 'ok';
  }
}
