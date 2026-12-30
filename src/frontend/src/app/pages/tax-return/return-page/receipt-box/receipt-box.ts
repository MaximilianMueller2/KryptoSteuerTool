import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Alert } from '../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { Receipt } from '../../../../core/api/models';

/** Belege zu einer Frage aufheben. Die App liest sie nicht, sie liegen nur griffbereit, falls das Finanzamt fragt. */
@Component({
  selector: 'ks-receipt-box',
  imports: [Alert, MatButtonModule, MatIconModule, MatProgressBarModule],
  templateUrl: './receipt-box.html',
  styleUrl: './receipt-box.scss',
})
export class ReceiptBox {
  private readonly api = inject(KsApi);

  readonly returnId = input.required<string>();
  /** Kennung der Frage; „notice“ ist der Steuerbescheid. */
  readonly question = input.required<string>();
  /** Name des Ordners, unter dem die Belege im ZIP liegen. */
  readonly label = input.required<string>();
  readonly action = input('Beleg hinzufügen');
  readonly receipts = input.required<Receipt[]>();
  readonly updated = output<Receipt[]>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly mine = computed(() => this.receipts().filter((r) => r.question === this.question()));

  protected pick(event: Event): void {
    const box = event.target as HTMLInputElement;
    const files = [...(box.files ?? [])];
    box.value = '';
    if (!files.length) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.uploadReceipts(this.returnId(), this.question(), this.label(), files).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.error.set(r.rejected.join(' ') || null);
        this.updated.emit(r.receipts);
      },
      error: (e: unknown) => this.fail(e),
    });
  }

  protected remove(r: Receipt): void {
    if (!confirm(`„${r.fileName}“ löschen? Die Datei wird aus der App entfernt.`)) return;
    this.api.deleteReceipt(this.returnId(), r.id).subscribe({ next: () => this.updated.emit(this.receipts().filter((x) => x.id !== r.id)), error: (e: unknown) => this.fail(e) });
  }

  private fail(e: unknown): void {
    this.busy.set(false);
    this.error.set(errorMessage(e));
  }
}
