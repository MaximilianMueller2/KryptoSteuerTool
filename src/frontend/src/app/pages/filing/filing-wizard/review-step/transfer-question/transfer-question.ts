import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../../core/api/ks-api';
import { Account, ReviewItem } from '../../../../../core/api/models';

const NEW_ACCOUNT = '__new__';

/** Auszahlung ohne Gegenstück: auf welches eigene Konto ging sie? Auf Wunsch legt die App das Wallet gleich an. */
@Component({
  selector: 'ks-transfer-question',
  imports: [Alert, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './transfer-question.html',
  styleUrl: './transfer-question.scss',
})
export class TransferQuestion {
  private readonly api = inject(KsApi);

  readonly item = input.required<ReviewItem>();
  readonly accounts = input.required<Account[]>();
  readonly saved = output<void>();

  protected readonly newAccount = NEW_ACCOUNT;
  /** Kein Ziel vorbelegt: Ein falscher Transfer wäre steuerlich folgenreich, deshalb wählt der Nutzer bewusst. */
  protected readonly target = signal<string | null>(null);
  protected readonly newName = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly others = computed(() => this.accounts().filter((a) => a.id !== this.item().accountId));
  protected readonly ready = computed(() => this.target() !== null && (this.target() !== NEW_ACCOUNT || this.newName().trim().length > 0));

  protected save(): void {
    const target = this.target();
    const transactionId = this.item().transactionId;
    if (!target || !transactionId) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.decideOwnTransfer(transactionId, target === NEW_ACCOUNT ? { newAccountName: this.newName().trim() } : { targetAccountId: target }).subscribe({
      next: () => {
        this.busy.set(false);
        this.saved.emit();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
