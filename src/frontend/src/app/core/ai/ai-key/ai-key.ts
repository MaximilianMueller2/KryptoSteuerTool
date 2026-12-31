import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../alert/alert';
import { errorMessage } from '../../api/ks-api';
import { AiStore } from '../ai-store';

/** Einmalige Einrichtung: eigenen Schlüssel für Gemini hinterlegen. Was dazwischen gehört, etwa eine Einwilligung, steht als Inhalt vor dem Knopf. Wer davon wissen muss, hört auf `AiStore.changed`. */
@Component({
  selector: 'ks-ai-key',
  imports: [Alert, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './ai-key.html',
  styleUrl: './ai-key.scss',
})
export class AiKey {
  private readonly store = inject(AiStore);

  /** Aufschrift des Knopfs. */
  readonly action = input('Prüfen und speichern');
  readonly saved = output();

  protected readonly key = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.store.save(this.key().trim()).subscribe({
      next: () => {
        // Nicht länger als nötig im Browser behalten.
        this.key.set('');
        this.busy.set(false);
        this.saved.emit();
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
