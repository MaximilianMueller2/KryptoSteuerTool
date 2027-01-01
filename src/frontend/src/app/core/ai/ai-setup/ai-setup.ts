import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { AccessGuide } from '../../access/access-guide';
import { AccessSteps } from '../../access/access-steps/access-steps';
import { Alert } from '../../alert/alert';
import { errorMessage } from '../../api/ks-api';
import { MoneyAiApi } from '../../api/money-ai-api';
import { StepFrame } from '../../steps/step-frame/step-frame';
import { AiConsentChoice } from '../ai-consent/ai-consent';
import { AiStore } from '../ai-store';

/** KI einschalten, Schritt für Schritt: Schlüssel holen, eintragen, und als eigene Frage, ob sie auch bei den eigenen Finanzen helfen darf. */
@Component({
  selector: 'ks-ai-setup',
  imports: [AccessSteps, AiConsentChoice, Alert, MatButtonModule, MatDialogModule, MatIconModule, StepFrame],
  templateUrl: './ai-setup.html',
  styleUrl: '../../access/access-window/access-window.scss',
})
export class AiSetup {
  private readonly store = inject(AiStore);
  private readonly money = inject(MoneyAiApi);
  private readonly ref = inject<MatDialogRef<AiSetup>>(MatDialogRef);

  protected readonly guide: AccessGuide = {
    name: 'KI einschalten',
    get: {
      heading: 'Schlüssel bei Google holen',
      lead: 'Die App arbeitet mit Gemini, der KI von Google. Dafür brauchst du einen eigenen Schlüssel, eine Art Passwort nur für diese App.',
      todo: ['Öffne die Seite von Google und melde dich mit deinem Google-Konto an.', 'Erstelle dort einen API-Schlüssel.', 'Kopiere ihn. Im nächsten Schritt fügst du ihn ein.'],
      site: { url: 'https://aistudio.google.com/apikey', label: 'Seite von Google öffnen' },
      facts: ['Kleine Mengen sind bei manchen Modellen kostenlos; was darüber hinausgeht, rechnet Google ab. Ein Abo von Gemini gilt hier nicht.'],
    },
    enter: {
      heading: 'Schlüssel hier einfügen', lead: '', label: 'Schlüssel', type: 'password', placeholder: 'AIza…',
      facts: ['Der Schlüssel liegt nur verschlüsselt auf deinem Rechner und geht nur an Google. Die Prüfung ist kostenlos.'],
    },
    save: (key) => this.store.save(key),
    done: { heading: 'Die KI ist eingeschaltet', lead: 'Gefragt wird erst, wenn du an einer passenden Stelle auf den Knopf drückst oder dort eine regelmäßige Prüfung einschaltest.' },
  };
  protected readonly view = signal<'key' | 'finance' | 'done'>('key');
  /** Nie vorbelegt: Einwilligen muss der Nutzer selbst. */
  protected readonly agreed = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly allowed = signal(false);
  protected readonly doneLead = computed(() => `${this.allowed() ? 'Sie darf auch bei deinen eigenen Finanzen helfen.' : 'Deine eigenen Finanzen bleiben außen vor.'} ${this.guide.done.lead}`);

  protected agree(): void {
    const active = this.store.active();
    if (!this.agreed() || !active || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    const failed = (e: unknown) => {
      this.busy.set(false);
      this.error.set(errorMessage(e));
    };
    // Eingewilligt wird in die Fassung, die der Server gerade kennt.
    this.money.get().subscribe({
      next: (v) => this.money.agree(active.id, v.terms).subscribe({
        next: () => {
          this.busy.set(false);
          this.allowed.set(true);
          this.store.changed.next();
          this.view.set('done');
        },
        error: failed,
      }),
      error: failed,
    });
  }

  /** Auch für die Taste Escape. */
  close(): void {
    this.ref.close();
  }
}
