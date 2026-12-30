import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../../core/alert/alert';
import { AiApi, AiProviderId } from '../../../core/api/ai-api';
import { errorMessage } from '../../../core/api/ks-api';

const GUIDES: Record<AiProviderId, { intro: string; site: string; url: string; steps: string[]; placeholder: string }> = {
  claude: {
    intro: 'Claude kommt von Anthropic. Du nutzt es mit einem eigenen Schlüssel und zahlst dort nur, was du verbrauchst, grob geschätzt 0,20 bis 1 $ je Analyse. Ein Abo von claude.ai gilt hier nicht.',
    site: 'platform.claude.com', url: 'https://platform.claude.com/', placeholder: 'sk-ant-…',
    steps: ['Lade unter „Billing“ ein kleines Guthaben auf. Lass das automatische Aufladen aus, dann ist Schluss, wenn es verbraucht ist.', 'Erstelle unter „API keys“ einen Schlüssel und füge ihn hier ein.'],
  },
  gemini: {
    intro: 'Gemini kommt von Google. Du nutzt es mit einem eigenen Schlüssel. Kleine Mengen sind bei manchen Modellen kostenlos; was darüber hinausgeht, rechnet Google ab. Ein Abo von Gemini gilt hier nicht.',
    site: 'aistudio.google.com', url: 'https://aistudio.google.com/apikey', placeholder: 'AIza…',
    steps: ['Erstelle dort einen API-Schlüssel und füge ihn hier ein.'],
  },
};

/** Einmalige Einrichtung: eigenen Schlüssel eines KI-Anbieters hinterlegen. */
@Component({
  selector: 'ks-ai-key',
  imports: [Alert, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './ai-key.html',
  styleUrl: './ai-key.scss',
})
export class AiKey {
  private readonly api = inject(AiApi);

  readonly provider = input.required<AiProviderId>();
  readonly saved = output<void>();

  protected readonly guide = computed(() => GUIDES[this.provider()]);
  protected readonly key = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.saveKey(this.provider(), this.key().trim()).subscribe({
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
