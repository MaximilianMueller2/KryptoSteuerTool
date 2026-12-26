import { Component, inject, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { AiApi } from '../../../core/api/ai-api';
import { errorMessage } from '../../../core/api/ks-api';

/** Einmalige Einrichtung: eigenen Schlüssel von Anthropic hinterlegen. */
@Component({
  selector: 'ks-ai-key',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './ai-key.html',
  styleUrl: './ai-key.scss',
})
export class AiKey {
  private readonly api = inject(AiApi);

  readonly saved = output<void>();

  protected readonly key = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.saveKey(this.key().trim()).subscribe({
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
